using System.Diagnostics;
using System.Text.Json;

using Cimplicity;

// Stage 1: read env vars.
// TODO: add exception handling

JsonSerializerOptions desererialiseOptions = new()
{
    IncludeFields = true
};

JsonSerializerOptions serialiseOptions = new()
{
    IncludeFields = true,
    WriteIndented = true,
};

Configuration? configuration = null;

// In the Nix sandbox $NIX_ATTRS_JSON_FILE is the only env var we can trust exists.

// Default stateful path
// TODO: configurable "artifacts" path
string outPath = "./artifacts/drv/ffmpreg-link.drv";

string? nixStructuredAttrsPath = Environment.GetEnvironmentVariable("NIX_ATTRS_JSON_FILE");
if (nixStructuredAttrsPath != null)
{
    string structredAttrs = File.ReadAllText(nixStructuredAttrsPath);
    Console.WriteLine(structredAttrs);

    FileStream structuredAttrsFile = File.Open(nixStructuredAttrsPath, FileMode.Open, FileAccess.Read);
    StructuredAttrs? structuredAttrs = JsonSerializer.Deserialize<StructuredAttrs>(structuredAttrsFile, desererialiseOptions);
    if (structuredAttrs == null)
    {
        Console.Error.WriteLine("NIX_ATTRS_JSON_FILE contains invalid json.");
        return -1;
    }

    Debug.Assert(structuredAttrs.configuration != null);
    Debug.Assert(structuredAttrs.outputs != null);

    configuration = structuredAttrs.configuration;
    outPath = structuredAttrs.outputs.@out;
}

// Outside the Nix sandbox (and only outside) $NIX_PARAMETERS will exist.
string? configurationPath = Environment.GetEnvironmentVariable("NIX_PARAMETERS");
if (configurationPath != null)
{
    FileStream configurationFile = File.Open(configurationPath, FileMode.Open, FileAccess.Read);
    configuration = JsonSerializer.Deserialize<Configuration>(configurationFile, desererialiseOptions);
    if (configuration == null)
    {
        Console.Error.WriteLine("NIX_PARAMETERS contains invalid json.");
        return -1;
    }
}

Debug.Assert(configuration != null, "Exactly one of NIX_ATTRS_JSON_FILE or NIX_PARAMETERS must be set.");
Debug.Assert(configuration.src != null, "src is null");
Debug.Assert(configuration.nix != null, "src is null");
Debug.Assert(configuration.gcc != null, "gcc is null");

// Read parameters which may override previous configuration
if (args.Length == 0)
{
    Console.Error.WriteLine("Missing path argument");
    return -1;
}

// Make the path absolute if it is not already absolute.
string root = args[0];
if (!Path.IsPathRooted(root))
{
    root = Directory.GetCurrentDirectory() + "/" + root;
}

// Stage 2: create derivations for each source file

DerivationBuilder builder = new(configuration, outPath, serialiseOptions);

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
