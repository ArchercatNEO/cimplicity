using System.Text;
using System.Text.Json;

using Cimplicity;

const string GCC_PATH = "/nix/store/hb2bs5fg5wkm04x565737qd5nh2hy5nk-gcc-wrapper-15.2.0/bin";
const string OUT_PLACEHOLDER = "/1rz4g4znpzjwh1xymhjpm42vipw92pr73vdgl6xs1hycac8kf2n9";

if (args.Length == 0)
{
    Console.Error.WriteLine("Missing path argument");
    return -1;
}

string root = Directory.GetCurrentDirectory() + "/" + args[0];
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
        inputs = []
    };

    ObjectWrapper wrapper = new()
    {
        name = name,
        drv = drv
    };

    objects.Add(wrapper);
}

StringBuilder script = new();
Dictionary<string, OutputType> outputs = new();
Dictionary<string, string> env = new()
{
    { "src", "your mum" }
};

JsonSerializerOptions terseOptions = new()
{
    IncludeFields = true,
};

// TODO: configure derivation
JsonSerializerOptions options = new()
{
    IncludeFields = true,
    WriteIndented = true,
};

foreach (ObjectWrapper wrapper in objects)
{
    // 
    outputs.Add(wrapper.name, new ContentAddressedFixed("text", "sha256-AAAAAAAAAAAAAAAAAAAAAAAAAAAAa"));
    env.Add(wrapper.name, wrapper.Placeholder());

    string json = JsonSerializer.Serialize(wrapper.drv, terseOptions);
    script.Append($"echo {json} > ${wrapper.name}\n");
}

Derivation build = new()
{
    version = 4,
    name = "cimplicity-configure",
    system = "x86_64-linux",
    builder = "/bin/sh",
    args = [
        "-c",
        script.ToString(),
    ],
    env = env,
    outputs = outputs,
    inputs = []
};



foreach (ObjectWrapper wrapper in objects)
{
    string path = $"{Directory.GetCurrentDirectory()}/artifacts/drv/{wrapper.name}.drv";
    string json = JsonSerializer.Serialize(wrapper.drv, options);
    File.WriteAllText(path, json);
}

string build_path = $"{Directory.GetCurrentDirectory()}/artifacts/drv/cimplicity.drv";
string build_json = JsonSerializer.Serialize(build, options);
File.WriteAllText(build_path, build_json);

return 0;