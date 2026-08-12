using System.Diagnostics;
using System.Text.Json;

using Cimplicity;

// Stage 1: read env vars.
// TODO: add exception handling

JsonSerializerOptions desererialiseOptions = new()
{
    PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    IncludeFields = true
};

JsonSerializerOptions serialiseOptions = new()
{
    PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    IncludeFields = true,
    WriteIndented = true,
};

bool localBuild = false;
string? structredAttrsPath = Environment.GetEnvironmentVariable("NIX_ATTRS_JSON_FILE");
if (structredAttrsPath == null)
{
    structredAttrsPath = Environment.GetEnvironmentVariable("NIX_ATTRS_LOCAL_JSON_FILE");
    localBuild = true;
}

if (structredAttrsPath == null)
{
    Console.Error.WriteLine("ERROR: NIX_ATTRS_JSON_FILE is not set.");
    return -1;
}

FileStream structuredAttrsFile = File.Open(structredAttrsPath, FileMode.Open, FileAccess.Read);
StructuredAttrs? structuredAttrs = JsonSerializer.Deserialize<StructuredAttrs>(structuredAttrsFile, desererialiseOptions);
if (structuredAttrs == null)
{
    Console.Error.WriteLine("ERROR: NIX_ATTRS_JSON_FILE contains invalid json.");
    return -1;
}

// Read parameters which may override previous configuration
if (args.Length == 0)
{
    Console.Error.WriteLine("ERROR: Missing path argument.");
    return -1;
}

// Make the path absolute if it is not already absolute.
string root = args[0];
if (!Path.IsPathRooted(root))
{
    root = Directory.GetCurrentDirectory() + "/" + root;
}

// Create either a local builder or a sandboxed builder.
DerivationBuilder builder;
if (localBuild)
{
    // We are performing a build outside the nix sandbox.
    builder = new DerivationBuilderLocal(root, structuredAttrs.Outputs.Obj!, structuredAttrs.Outputs.Bin!);
}
else
{
    // We are performing a build inside the nix sandbox.
    builder = new DerivationBuilderNix(structuredAttrs.Configuration, structuredAttrs.Outputs.Out, serialiseOptions);
}

List<string> directoryStack = [root];
while (directoryStack.Count != 0)
{
    string directory = directoryStack.Last();
    directoryStack.RemoveAt(directoryStack.Count - 1);

    string[] directories = Directory.GetDirectories(directory);
    directoryStack.AddRange(directories);

    string[] files = Directory.GetFiles(directory);
    foreach (string filePath in files)
    {
        string extension = Path.GetExtension(filePath);
        if (extension == ".c")
        {
            // TODO: other c/c++ extensions
            string relative = Path.GetRelativePath(root, filePath);
            builder.AddObject(relative);
        }
        else if (extension == ".h")
        {
            // Header files are expected in c projects
            // TODO: should we also handle generating $dev here?
        }
        else
        {
            Console.Error.WriteLine("Unknown file extension " + filePath);
        }
    }
}

builder.LinkObjects();

return 0;
