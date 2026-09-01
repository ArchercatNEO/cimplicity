namespace Cimplicity;

public class StructuredAttrs
{
    public required string System { get; set; }
    public required StructuredOutputs Outputs { get; set; }
    public required Configuration Configuration { get; set; }
}

public class StructuredOutputs
{
    public required string Out { get; set; }
    public string? Obj { get; set; }
    public string? Bin { get; set; }
}

public class Configuration
{
    const string NIX_STORE = "/nix/store/";

    public required string name;
    public required string src;

    public required string nix;
    public required Dictionary<string, string> gcc;
    public required Dictionary<string, Dependency> Dependencies { get; set; }

    public string SrcPath()
    {
        return src;
    }

    public string SrcHash()
    {
        // TODO: not magic number
        return src.Substring(NIX_STORE.Length, 27);
    }

    public string GccPath()
    {
        string gccRoot = gcc["out"];
        return gccRoot + "/bin/gcc";
    }

    public string GccDrv()
    {
        string gccDrv = gcc["drv"];
        return gccDrv.Substring(NIX_STORE.Length);
    }
}

public class Dependency
{
    public required string DrvPath { get; set; }
    public required string LibPath { get; set; }
    public required string IncludePath { get; set; }
}