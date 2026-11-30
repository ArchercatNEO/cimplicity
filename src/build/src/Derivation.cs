using System.Text.Json.Serialization;

namespace Cimplicity;

public struct ObjectWrapper
{
    public string name;
    public Derivation drv;

    public readonly string Placeholder()
    {
        return "ooo";
    }
}

public struct Derivation
{
    // Derivation format version
    public int version;

    // Unique ID of derivation + system it is for
    public string name;
    public string system;

    // Probably /bin/sh or /nix/store/<hash>-cimplicity
    public string builder;
    public string[] args;
    public Dictionary<string, string> env;

    // I/O
    public Dictionary<string, OutputType> outputs;
    public Inputs inputs;
}

public struct Output
{
    public Dictionary<string, Output> dynamicOutputs;
    public List<string> outputs;
}

public struct Inputs
{
    public List<string> srcs;

    public Dictionary<string, Output> drvs;
}

[JsonDerivedType(typeof(InputAddressed))]
[JsonDerivedType(typeof(ContentAddressedFixed))]
[JsonDerivedType(typeof(ContentAddressedFloating))]
public abstract record OutputType;

public record InputAddressed(string path) : OutputType;
public record ContentAddressedFixed(string method, string hash) : OutputType;
public record ContentAddressedFloating(string method, string hashAlgo) : OutputType;
