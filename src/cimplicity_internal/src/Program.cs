using System.Text;
using System.Text.Json;

using Cimplicity;

const string GCC_HASH = "hb2bs5fg5wkm04x565737qd5nh2hy5nk-gcc-wrapper-15.2.0";
const string GCC_PATH = "/nix/store/hb2bs5fg5wkm04x565737qd5nh2hy5nk-gcc-wrapper-15.2.0/bin";



const string OUT_PLACEHOLDER = "/1rz4g4znpzjwh1xymhjpm42vipw92pr73vdgl6xs1hycac8kf2n9";

// TODO: configure json serializers further.
JsonSerializerOptions terseOptions = new()
{
    IncludeFields = true,
};

JsonSerializerOptions options = new()
{
    IncludeFields = true,
    WriteIndented = true,
};

// TODO: support more arguments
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

// TODO optimise significantly
List<string> GetFiles(string src)
{
    string[] files = Directory.GetFiles(src);
    List<string> extended = Directory.GetDirectories(src)
        .SelectMany(GetFiles)
        .ToList();

    extended.AddRange(files);
    return extended;
}

List<ObjectWrapper> objects = [];
foreach (string subpath in GetFiles(root))
{
    string extension = Path.GetExtension(subpath);
    if (extension != ".c")
    {
        // TODO: other c/c++ extensions
        Console.Error.WriteLine("Skipping file " + subpath);
        continue;
    }

    string relative = Path.GetRelativePath(root, subpath);
    string name = Path.ChangeExtension(relative, null).Replace('/', '_');
    Console.WriteLine(name);

    Derivation drv = new()
    {
        version = 4,
        name = "cimplicity-" + name,
        system = "x86_64-linux",
        builder = GCC_PATH,
        args = [
            $"$src/{relative}",
            "-o",
            "$out"
        ],
        env = new()
        {
            {"src", "your mum"},
            {"out", OUT_PLACEHOLDER}
        },
        outputs = new()
        {
            {"out", new ContentAddressedFloating("nar", "sha256")}
        },
        inputs = new()
        {
            srcs = [
                GCC_HASH
            ],
        }
    };

    ObjectWrapper wrapper = new()
    {
        name = name,
        drv = drv
    };

    objects.Add(wrapper);
}

// Stage 1: Create a derivation which generates a .drv for each file.

// If $drv exists, we are in the nix builder.
// Otherwise write to the assumed impure path
string? drvRoot = Environment.GetEnvironmentVariable("drv");
drvRoot ??= $"{Directory.GetCurrentDirectory()}/artifacts/drv/";

StringBuilder script = new();
Dictionary<string, OutputType> outputs = new();
Dictionary<string, string> env = new();

foreach (ObjectWrapper wrapper in objects)
{
    // Write .drv to $drv
    string drvPath = drvRoot + $"{wrapper.name}.drv";
    string drvJson = JsonSerializer.Serialize(wrapper.drv, terseOptions);
    File.WriteAllText(drvPath, drvJson);

    // Add .drv as an output of stage1.
    // TODO: calculate hash of .drv
    outputs.Add(wrapper.name, new ContentAddressedFixed("text", "sha256-AAAAAAAAAAAAAAAAAAAAAAAAAAAAA"));
    env.Add(wrapper.name, wrapper.Placeholder());
    script.Append($"cp $drv/{wrapper.name}.drv ${wrapper.name}\n");
}

// TODO inputs (coreutils)
Derivation stage1 = new()
{
    version = 4,
    name = "cimplicity-stage1",
    system = "x86_64-linux",
    builder = "/bin/sh",
    args = [
        "-c",
        script.ToString(),
    ],
    env = env,
    outputs = outputs,
    inputs = new()
    {

    }
};

string stage1Path = $"{Directory.GetCurrentDirectory()}/artifacts/drv/cimplicity.drv";
string stage1Json = JsonSerializer.Serialize(stage1, options);
File.WriteAllText(stage1Path, stage1Json);

// Stage 2: Create a derivation which uses all previous .drvs as inputs to compile the final binary.

Derivation stage2 = new()
{
    version = 4,
    name = "cimplicity-stage2",
    system = "x86_64-linux",
    builder = "/bin/sh",
    args = [
        "-c",
        script.ToString(),
    ],
    env = env,
    outputs = outputs,
    inputs = new()
    {

    }
};

return 0;
