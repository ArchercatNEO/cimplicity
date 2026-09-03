using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace Cimplicity;

public interface DerivationBuilder
{
    public void AddObject(string filePath);
    public void LinkObjects();
}

public class DerivationBuilderLocal : DerivationBuilder
{
    string projectRoot;
    string srcPrefix;
    string objPrefix;
    string binPrefix;
    List<string> ccArgs;
    List<string> linkArgs;
    List<string> objects;
    List<CompileCommand> compileCommands;

    public DerivationBuilderLocal(string projectRoot, string srcPrefix, string objPrefix, string binPrefix, Configuration configuration)
    {
        this.projectRoot = projectRoot;
        this.srcPrefix = srcPrefix;
        this.objPrefix = objPrefix;
        this.binPrefix = binPrefix;
        this.ccArgs = new List<string>();
        this.linkArgs = new List<string>();
        this.objects = new List<string>();
        this.compileCommands = new List<CompileCommand>();

        ccArgs.Add("-c");

        foreach (var (name, dependency) in configuration.Dependencies)
        {
            ccArgs.Add($"-isystem{dependency.IncludePath}");
            linkArgs.Add($"-L{dependency.LibPath} -l{name}");
        }
    }

    public void AddObject(string filePath)
    {
        string srcPath = srcPrefix + "/" + filePath;
        string objPath = objPrefix + "/" + filePath + ".o";

        DirectoryInfo? objDir = Directory.GetParent(objPath);
        Debug.Assert(objDir != null);
        objDir.Create();

        string args = string.Join(' ', ccArgs);
        args += $" -o {objPath} {srcPath}";
        Console.WriteLine("gcc " + args);

        Process compile = new Process();
        compile.StartInfo.FileName = "gcc";
        compile.StartInfo.Arguments = args;
        compile.Start();
        compile.WaitForExit();

        objects.Add(objPath);

        CompileCommand command = new()
        {
            Command = $"gcc {args}",
            Directory = projectRoot,
            File = srcPath,
            Output = objPath
        };

        compileCommands.Add(command);
    }

    public void LinkObjects()
    {
        string executablePath = binPrefix + "/" + "ffmpreg";
        DirectoryInfo? executableDir = Directory.GetParent(executablePath);
        Debug.Assert(executableDir != null);
        executableDir.Create();

        string args = string.Join(' ', linkArgs);

        StringBuilder objects = new();
        foreach (string objectPath in this.objects)
        {
            objects.Append(objectPath + " ");
        }

        Process compile = new Process();
        compile.StartInfo.FileName = "gcc";
        compile.StartInfo.Arguments = $"-o {executablePath} {args} {objects}";
        compile.Start();
        compile.WaitForExit();

        JsonSerializerOptions options = new()
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        };

        string compileCommands = JsonSerializer.Serialize(this.compileCommands, options);
        File.WriteAllText("./artifacts/compile_commands.json", compileCommands);
    }
}

public class DerivationBuilderNix : DerivationBuilder
{
    // Fields common to all derivations
    string packageName;
    string system;
    string gccPath;
    string nixPath;
    Hasher hasher;
    JsonSerializerOptions jsonOptions;

    // Object derivation fields
    Dictionary<string, string> objEnv;
    Dictionary<string, OutputType> objOutputs;
    List<string> objInputSrcs;
    Dictionary<string, Output> objInputDrvs;
    List<string> ccArgs;

    // Link derivation fields
    List<string> linkArgs;
    Dictionary<string, string> linkEnv;
    Dictionary<string, OutputType> linkOutputs;
    List<string> linkInputSrcs;
    Dictionary<string, Output> linkInputDrvs;

    // File paths
    string srcPath;
    string outPath;

    public DerivationBuilderNix(Configuration configuration, string outPath, JsonSerializerOptions jsonOptions)
    {
        packageName = configuration.name;
        system = "x86_64-linux"; // TODO

        gccPath = configuration.gcc["out"] + "/bin/gcc";
        nixPath = configuration.nix + "/bin/nix";

        hasher = new Hasher();

        this.jsonOptions = jsonOptions;

        objEnv = new();

        objOutputs = new();
        objOutputs.Add("out", new ContentAddressedFloating("nar", "sha256"));

        // TODO: not magic numbers
        string srcHash = configuration.src.Substring(11, 39);
        objInputSrcs = new();
        objInputSrcs.Add(srcHash);

        string gccDrvHash = configuration.gcc["drv"].Substring(11);
        Output gccDrv = new()
        {
            dynamicOutputs = new(),
            outputs = ["out"]
        };

        objInputDrvs = new();
        objInputDrvs.Add(gccDrvHash, gccDrv);

        string outPlaceholder = hasher.PlaceholderStandard("out");

        ccArgs = new List<string>();
        ccArgs.Add("-c");
        ccArgs.Add("-o");
        ccArgs.Add(outPlaceholder);

        linkArgs = new();
        linkArgs.Add("-o");
        linkArgs.Add(outPlaceholder);

        linkEnv = new();

        linkOutputs = new();
        linkOutputs.Add("out", new ContentAddressedFloating("nar", "sha256"));

        linkInputSrcs = new();

        linkInputDrvs = new();
        linkInputDrvs.Add(gccDrvHash, gccDrv);

        this.srcPath = configuration.src;
        this.outPath = outPath;

        foreach (var (name, dependency) in configuration.Dependencies)
        {
            ccArgs.Add($"-isystem{dependency.IncludePath}");
            linkArgs.Add($"-L{dependency.LibPath}");
            linkArgs.Add($"-l{name}");
        }
    }

    /// <summary>
    /// 68 +- 1
    /// </summary>
    public void AddObject(string srcFilePath)
    {
        string flatFilePath = srcFilePath.Replace('/', '-');
        string saltedOutputName = "obj-" + flatFilePath + ".o";

        List<string> args = [..ccArgs, $"{srcPath}/{srcFilePath}"];
        Console.WriteLine(string.Join(' ', args));

        Derivation drv = new()
        {
            version = 4,
            name = $"{packageName}-{saltedOutputName}",
            system = system,
            builder = gccPath,
            args = args.ToArray(),
            env = objEnv,
            outputs = objOutputs,
            inputs = new()
            {
                srcs = objInputSrcs,
                drvs = objInputDrvs
            }
        };

        string objectJson = JsonSerializer.Serialize(drv, jsonOptions);

        Process nixRpc = new Process();
        nixRpc.StartInfo.FileName = nixPath;
        nixRpc.StartInfo.Arguments = $"--extra-experimental-features nix-command --extra-experimental-features ca-derivations derivation add";
        nixRpc.StartInfo.RedirectStandardInput = true;
        nixRpc.StartInfo.RedirectStandardOutput = true;

        nixRpc.Start();
        nixRpc.StandardInput.Write(objectJson);
        nixRpc.StandardInput.Close();
        nixRpc.WaitForExit();

        string storePath = nixRpc.StandardOutput.ReadToEnd().Trim();

        string objectPlaceholder = hasher.PlaceholderContentAddressed(storePath, "out");
        linkArgs.Add(objectPlaceholder);

        string objectHash = storePath.Substring(11);
        Output objectDrv = new()
        {
            outputs = ["out"],
            dynamicOutputs = new(),
        };

        linkInputDrvs.Add(objectHash, objectDrv);
    }

    public void LinkObjects()
    {
        Derivation link = new()
        {
            version = 4,
            name = $"{packageName}-link",
            system = system,
            builder = gccPath,
            args = linkArgs.ToArray(),
            env = linkEnv,
            outputs = linkOutputs,
            inputs = new()
            {
                srcs = linkInputSrcs,
                drvs = linkInputDrvs
            }
        };

        string linkJson = JsonSerializer.Serialize(link, jsonOptions);
        Console.Write(linkJson);

        Process nixRpc = new Process();
        nixRpc.StartInfo.FileName = nixPath;
        nixRpc.StartInfo.Arguments = $"--extra-experimental-features nix-command --extra-experimental-features ca-derivations derivation add";
        nixRpc.StartInfo.RedirectStandardInput = true;
        nixRpc.StartInfo.RedirectStandardOutput = true;

        nixRpc.Start();
        nixRpc.StandardInput.Write(linkJson);
        nixRpc.StandardInput.Close();
        nixRpc.WaitForExit();

        string storePath = nixRpc.StandardOutput.ReadToEnd().Trim();
        string atermText = File.ReadAllText(storePath);

        File.WriteAllText(outPath, atermText);
    }
}
