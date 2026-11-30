using System.Diagnostics;
using System.Diagnostics.Tracing;
using System.Text;
using System.Text.Json;
using Cimplicity.Types;

namespace Cimplicity.Build;

public enum TargetType
{
    Unknown,
    Executable,
    Library
}

public interface IDerivationBuilder
{
    public void SetTargetType(TargetType targetType);
    public void AddObject(string filePath);
    public void AddHeader(string filePath);
    public void LinkObjects();
}

public class DerivationBuilderLocal : IDerivationBuilder
{
    private TargetType _targetType;

    // In/Out paths
    private string _name;
    private string _projectRoot;
    private string _srcPrefix;
    private string _outPrefix;
    private string _objPrefix;
    private string _binPrefix;
    private string _devPrefix;
    private string _libPrefix;
    // Toolchain paths
    private string _compiler;
    private string _compilerPath;
    // Args
    private List<string> _ccArgs;
    private List<string> _linkArgs;
    private List<string> _objects;
    private List<CompileCommand> _compileCommands;

    public DerivationBuilderLocal(StructuredAttrs attrs, string target)
    {
        Debug.Assert(attrs.Outputs.Obj != null);
        Debug.Assert(attrs.Outputs.Bin != null);
        Debug.Assert(attrs.Outputs.Dev != null);
        Debug.Assert(attrs.Outputs.Lib != null);

        Configuration configuration = attrs.Packages[target];
        string relativePath = Path.GetRelativePath(attrs.Root, configuration.Src);
        string absolutePath = Path.GetFullPath(relativePath);

        _targetType = TargetType.Unknown;
        _name = target;
        _projectRoot = Directory.GetCurrentDirectory();
        _srcPrefix = absolutePath;
        _outPrefix = Path.GetFullPath(attrs.Outputs.Out);
        _objPrefix = Path.GetFullPath(attrs.Outputs.Obj) + $"/{configuration.Name}";
        _binPrefix = Path.GetFullPath(attrs.Outputs.Bin) + $"/{configuration.Name}/{configuration.Name}";
        _devPrefix = Path.GetFullPath(attrs.Outputs.Dev);
        _libPrefix = Path.GetFullPath(attrs.Outputs.Lib);
        _ccArgs = new List<string>();
        _linkArgs = new List<string>();
        _objects = new List<string>();
        _compileCommands = new List<CompileCommand>();

        _ccArgs.Add("-c");

        foreach (string feature in configuration.Features)
        {
            string uppercase = feature.ToUpper();
            string macro = $"FEATURE_{uppercase}";
            _ccArgs.Add("-D");
            _ccArgs.Add(macro);
        }

        foreach (var (name, library) in configuration.Dependencies.Libraries)
        {
            _ccArgs.Add($"-isystem{library.IncludePath}");
            _linkArgs.Add($"-L{library.LibPath} -l{name}");
        }

        foreach (var (name, local) in configuration.Dependencies.Local)
        {
            _linkArgs.Add($"-L{_libPrefix}/{name}");
            _linkArgs.Add($"-l{name}");
            _linkArgs.Add($"-Wl,-rpath={_libPrefix}/{name}");
        }

        if (configuration.Dependencies.Local.Count != 0)
        {
            _ccArgs.Add($"-isystem{_devPrefix}");
        }


        foreach (var (name, executable) in configuration.Dependencies.Executables)
        {
            if (executable.Type == "compiler")
            {
                _compiler = name;
                _compilerPath = executable.BinPath + "/" + name;
            }
        }

        Debug.Assert(_compiler != null);
        Debug.Assert(_compilerPath != null);
    }

    public void SetTargetType(TargetType targetType)
    {
        _targetType = targetType;
    }

    public void AddObject(string filePath)
    {
        Debug.Assert(_targetType != TargetType.Unknown);

        string srcPath = _srcPrefix + "/" + filePath;
        string objPath = _objPrefix + "/" + filePath + ".o";

        DirectoryInfo? objDir = Directory.GetParent(objPath);
        Debug.Assert(objDir != null);
        objDir.Create();

        string args = string.Join(' ', _ccArgs);
        args += $" -o {objPath} {srcPath}";
        if (_targetType == TargetType.Library)
        {
            args += " -fPIC";
        }

        Console.WriteLine($"{_compiler} {args}");

        Process compile = new Process();
        compile.StartInfo.FileName = _compilerPath;
        compile.StartInfo.Arguments = args;
        compile.Start();
        compile.WaitForExit();

        _objects.Add(objPath);

        CompileCommand command = new()
        {
            Command = $"{_compiler} {args}",
            Directory = _projectRoot,
            File = srcPath,
            Output = objPath
        };

        _compileCommands.Add(command);
    }

    public void AddHeader(string filePath)
    {
        string devPrefix = _devPrefix + $"/{_name}";
        string srcPath = _srcPrefix + "/" + filePath;
        string dstPath = devPrefix + "/" + filePath;

        DirectoryInfo? directory = Directory.GetParent(dstPath);
        Debug.Assert(directory != null);
        directory.Create();

        File.Copy(srcPath, dstPath, true);
    }

    public void LinkObjects()
    {
        string outpath;
        if (_targetType == TargetType.Executable)
        {
            outpath = _binPrefix;
            DirectoryInfo? executableDir = Directory.GetParent(outpath);
            Debug.Assert(executableDir != null);
            executableDir.Create();
        }
        else
        {
            outpath = _libPrefix + $"/{_name}/lib{_name}.so";
            DirectoryInfo? libDir = Directory.GetParent(outpath);
            Debug.Assert(libDir != null);
            libDir.Create();
        }

        string args = string.Join(' ', _linkArgs);
        if (_targetType == TargetType.Library)
        {
            args += " -shared";
        }

        StringBuilder objects = new();
        foreach (string objectPath in this._objects)
        {
            objects.Append(objectPath + " ");
        }

        Console.WriteLine($"{_compiler} -o {outpath} {args} {objects}");

        Process compile = new Process();
        compile.StartInfo.FileName = _compilerPath;
        compile.StartInfo.Arguments = $"-o {outpath} {args} {objects}";
        compile.Start();
        compile.WaitForExit();

        JsonSerializerOptions options = new()
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        };

        string compileCommands = JsonSerializer.Serialize(this._compileCommands, options);
        string compilePath = Path.GetFullPath(_outPrefix) + "/compile_commands.json";
        File.WriteAllText(compilePath, compileCommands);
    }
}

public class DerivationBuilderNix : IDerivationBuilder
{
    // Fields common to all derivations
    string _packageName;
    string _system;
    string _compiler;
    string _compilerPath;
    string _nixPath;
    Hasher _hasher;
    JsonSerializerOptions _jsonOptions;

    // Object derivation fields
    Dictionary<string, string> _objEnv;
    Dictionary<string, OutputType> _objOutputs;
    List<string> _objInputSrcs;
    Dictionary<string, Output> _objInputDrvs;
    List<string> _ccArgs;

    // Link derivation fields
    List<string> _linkArgs;
    Dictionary<string, string> _linkEnv;
    Dictionary<string, OutputType> _linkOutputs;
    List<string> _linkInputSrcs;
    Dictionary<string, Output> _linkInputDrvs;

    // File paths
    string _srcPath;
    string _outPath;

    public DerivationBuilderNix(StructuredAttrs attrs, string target, JsonSerializerOptions jsonOptions)
    {
        Configuration configuration = attrs.Packages[target];
        _packageName = configuration.Name;
        _system = "x86_64-linux"; // TODO

        foreach (var (name, executable) in configuration.Dependencies.Executables)
        {
            if (executable.Type == "compiler")
            {
                _compiler = name;
                _compilerPath = executable.BinPath + "/" + name;
            }

            if (executable.Type == "nix")
            {
                _nixPath = executable.BinPath + "/" + name;
            }
        }

        Debug.Assert(_compiler != null);
        Debug.Assert(_compilerPath != null);
        Debug.Assert(_nixPath != null);

        _hasher = new Hasher();

        this._jsonOptions = jsonOptions;

        _objEnv = new();

        _objOutputs = new();
        _objOutputs.Add("out", new ContentAddressedFloating("nar", "sha256"));

        // TODO: not magic numbers
        string? srcHash = configuration.DependencyHash("src");
        _objInputSrcs = new();
        _objInputSrcs.Add(srcHash);

        string? compilerDrvHash = configuration.DependencyHash(_compiler);
        Output compilerDrv = new()
        {
            dynamicOutputs = new(),
            outputs = ["out"]
        };

        _objInputDrvs = new();
        _objInputDrvs.Add(compilerDrvHash, compilerDrv);

        string outPlaceholder = _hasher.PlaceholderStandard("out");

        _ccArgs = new List<string>();
        _ccArgs.Add("-c");
        _ccArgs.Add("-o");
        _ccArgs.Add(outPlaceholder);

        _linkArgs = new();
        _linkArgs.Add("-o");
        _linkArgs.Add(outPlaceholder);

        _linkEnv = new();

        _linkOutputs = new();
        _linkOutputs.Add("out", new ContentAddressedFloating("nar", "sha256"));

        _linkInputSrcs = new();

        _linkInputDrvs = new();
        _linkInputDrvs.Add(compilerDrvHash, compilerDrv);

        this._srcPath = configuration.Src;
        this._outPath = attrs.Outputs.Out;

        foreach (var (name, dependency) in configuration.Dependencies.Libraries)
        {
            _ccArgs.Add($"-isystem{dependency.IncludePath}");
            _linkArgs.Add($"-L{dependency.LibPath}");
            _linkArgs.Add($"-l{name}");
        }
    }

    public void SetTargetType(TargetType targetType)
    {

    }

    /// <summary>
    /// 68 +- 1
    /// </summary>
    public void AddObject(string srcFilePath)
    {
        string flatFilePath = srcFilePath.Replace('/', '-');
        string saltedOutputName = "obj-" + flatFilePath + ".o";

        List<string> args = [.. _ccArgs, $"{_srcPath}/{srcFilePath}"];
        Console.WriteLine(string.Join(' ', args));

        Derivation drv = new()
        {
            version = 4,
            name = $"{_packageName}-{saltedOutputName}",
            system = _system,
            builder = _compilerPath,
            args = args.ToArray(),
            env = _objEnv,
            outputs = _objOutputs,
            inputs = new()
            {
                srcs = _objInputSrcs,
                drvs = _objInputDrvs
            }
        };

        string objectJson = JsonSerializer.Serialize(drv, _jsonOptions);

        Process nixRpc = new Process();
        nixRpc.StartInfo.FileName = _nixPath;
        nixRpc.StartInfo.Arguments = $"--extra-experimental-features nix-command --extra-experimental-features ca-derivations derivation add";
        nixRpc.StartInfo.RedirectStandardInput = true;
        nixRpc.StartInfo.RedirectStandardOutput = true;

        nixRpc.Start();
        nixRpc.StandardInput.Write(objectJson);
        nixRpc.StandardInput.Close();
        nixRpc.WaitForExit();

        string storePath = nixRpc.StandardOutput.ReadToEnd().Trim();

        string objectPlaceholder = _hasher.PlaceholderContentAddressed(storePath, "out");
        _linkArgs.Add(objectPlaceholder);

        string objectHash = storePath.Substring(11);
        Output objectDrv = new()
        {
            outputs = ["out"],
            dynamicOutputs = new(),
        };

        _linkInputDrvs.Add(objectHash, objectDrv);
    }

    public void AddHeader(string filePath)
    {

    }

    public void LinkObjects()
    {
        Derivation link = new()
        {
            version = 4,
            name = $"{_packageName}-link",
            system = _system,
            builder = _compilerPath,
            args = _linkArgs.ToArray(),
            env = _linkEnv,
            outputs = _linkOutputs,
            inputs = new()
            {
                srcs = _linkInputSrcs,
                drvs = _linkInputDrvs
            }
        };

        string linkJson = JsonSerializer.Serialize(link, _jsonOptions);
        Console.Write(linkJson);

        Process nixRpc = new Process();
        nixRpc.StartInfo.FileName = _nixPath;
        nixRpc.StartInfo.Arguments = $"--extra-experimental-features nix-command --extra-experimental-features ca-derivations derivation add";
        nixRpc.StartInfo.RedirectStandardInput = true;
        nixRpc.StartInfo.RedirectStandardOutput = true;

        nixRpc.Start();
        nixRpc.StandardInput.Write(linkJson);
        nixRpc.StandardInput.Close();
        nixRpc.WaitForExit();

        string storePath = nixRpc.StandardOutput.ReadToEnd().Trim();
        string atermText = File.ReadAllText(storePath);

        File.WriteAllText(_outPath, atermText);
    }
}
