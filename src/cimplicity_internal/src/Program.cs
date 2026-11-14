using System.Text.Json;

using Cimplicity;
using Cimplicity.Build;
using Cimplicity.Types;

// Stage 1: read env vars.
// TODO: add exception handling

JsonSerializerOptions deserializeOptions = new()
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
StructuredAttrs? structuredAttrs = JsonSerializer.Deserialize<StructuredAttrs>(structuredAttrsFile, deserializeOptions);
if (structuredAttrs == null)
{
    Console.Error.WriteLine("ERROR: NIX_ATTRS_JSON_FILE contains invalid json.");
    return -1;
}

// Read parameters which may override previous configuration
string? target = null;
for (int i = 0; i < args.Length; i++)
{
    if (args[i] == "--package")
    {
        i += 1;
        target = args[i];
        continue;
    }
}

if (target == null)
{
    Console.Error.WriteLine("ERROR: Several possible build targets.");
    return -1;
}

// Create either a local builder or a sandboxed builder.
string srcPrefix;
IDerivationBuilder builder;
if (localBuild)
{
    // We are performing a build outside the nix sandbox.
    Configuration configuration = structuredAttrs.Packages[target];
    string relativeSrc = Path.GetRelativePath(structuredAttrs.Root, configuration.Src);
    srcPrefix = Path.GetFullPath(relativeSrc);
    builder = new DerivationBuilderLocal(structuredAttrs, target);
}
else
{
    // We are performing a build inside the nix sandbox.
    Configuration configuration = structuredAttrs.Packages[target];
    srcPrefix = configuration.Src;
    builder = new DerivationBuilderNix(structuredAttrs, target, serialiseOptions);
}

List<string> directoryStack = [srcPrefix];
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
            string relative = Path.GetRelativePath(srcPrefix, filePath);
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
