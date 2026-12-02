using System.Diagnostics;
using System.Text.Json;
using Cimplicity.Build;
using Cimplicity.Types;

// Stage 1: read env vars.
// TODO: add exception handling

Hasher hasher = new();

string expectedCaHash = "/0c6rn30q4frawknapgwq386zq358m8r6msvywcvc89n6m5p2dgbz";
string experimentalCaHash = hasher.PlaceholderContentAddressed("/nix/store/g1w7hy3qg1w7hy3qg1w7hy3qg1w7hy3q-foo.drv", "out");
Debug.Assert(expectedCaHash == experimentalCaHash);

string expectedDynHash = "/0gn6agqxjyyalf0dpihgyf49xq5hqxgw100f0wydnj6yqrhqsb3w";
string expCaHash = hasher.PlaceholderContentAddressed("/nix/store/g1w7hy3qg1w7hy3qg1w7hy3qg1w7hy3q-foo.drv.drv", "out");
string expDynHash = hasher.PlaceholderDynamic("/nix/store/g1w7hy3qg1w7hy3qg1w7hy3qg1w7hy3q-foo.drv.drv", "out", "out");
Debug.Assert(expectedDynHash == expDynHash);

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
if (localBuild)
{
    // We are performing a build outside the nix sandbox.
    BuildLocalConfiguration(target);
}
else
{
    // We are performing a build inside the nix sandbox.
    Configuration configuration = structuredAttrs.Packages[target];
    string srcPrefix = configuration.Src;
    DerivationBuilderNix builder = new(structuredAttrs, target, serialiseOptions);
    BuildTarget(srcPrefix, builder);
}

void BuildLocalConfiguration(string target)
{
    Configuration configuration = structuredAttrs.Packages[target];
    foreach (var (localDep, _) in configuration.Dependencies.Local)
    {
        BuildLocalConfiguration(localDep);
    }

    string relativeSrc = Path.GetRelativePath(structuredAttrs.Root, configuration.Src);
    string srcPrefix = Path.GetFullPath(relativeSrc);
    DerivationBuilderLocal builder = new(structuredAttrs, target);
    BuildTarget(srcPrefix, builder);
}

void BuildTarget(string srcPrefix, IDerivationBuilder builder)
{
    string[] rootFiles = Directory.GetFiles(srcPrefix);
    foreach (string rootPath in rootFiles)
    {
        string rootFile = Path.GetFileName(rootPath);
        if (rootFile == "main.c")
        {
            builder.SetTargetType(TargetType.Executable);
            break;
        }

        if (rootFile == "lib.c")
        {
            builder.SetTargetType(TargetType.Library);
            break;
        }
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
                // TODO: other c/c++ extensions
                string relative = Path.GetRelativePath(srcPrefix, filePath);
                builder.AddHeader(relative);
            }
            else
            {
                Console.Error.WriteLine("Unknown file extension " + filePath);
            }
        }
    }

    builder.LinkObjects();
}


return 0;
