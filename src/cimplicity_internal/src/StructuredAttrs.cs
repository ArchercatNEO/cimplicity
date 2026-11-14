namespace Cimplicity.Build;

public class StructuredAttrs
{
    public string Root { get; set; }
    public required string System { get; set; }
    public required StructuredOutputs Outputs { get; set; }
    public required Dictionary<string, Configuration> Packages { get; set; }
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
    const int HASH_LENGTH = 27;

    public required string Name { get; set; }
    public required string Src { get; set; }
    public required List<string> Features { get; set; }
    public required Dependencies Dependencies { get; set; }

    public string? DependencyHash(string dependency)
    {
        if (dependency == "src")
        {
            return Src.Substring(NIX_STORE.Length, HASH_LENGTH);
        }

        foreach (var (name, library) in Dependencies.Libraries)
        {
            if (name == dependency)
            {
                return library.DrvPath.Substring(NIX_STORE.Length, HASH_LENGTH);
            }
        }

        foreach (var (name, executable) in Dependencies.Executables)
        {
            if (name == dependency)
            {
                return executable.DrvPath.Substring(NIX_STORE.Length, HASH_LENGTH);
            }
        }

        return null;
    }
}

public class Dependencies
{
    public required Dictionary<string, ExecutableDependency> Executables { get; set; }
    public required Dictionary<string, LibraryDependency> Libraries { get; set; }
}

public class Dependency
{
    public required string DrvPath { get; set; }
    public required string Type { get; set; }
}

public class LibraryDependency : Dependency
{
    public required string LibPath { get; set; }
    public required string IncludePath { get; set; }
}

public class ExecutableDependency : Dependency
{
    public required string BinPath { get; set; }
}