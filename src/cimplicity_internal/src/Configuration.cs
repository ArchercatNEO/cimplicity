namespace Cimplicity;

public class Configuration
{
    const string NIX_STORE = "/nix/store/";

    public required string name;
    public required string src;

    public required string nix;
    public required Dictionary<string, string> gcc;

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

public class StructuredAttrs
{
    public required Configuration configuration;
    public required StructuredOutputs outputs;
}

public class StructuredOutputs
{
    public required string @out;
}
