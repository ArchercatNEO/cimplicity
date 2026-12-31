namespace Cimplicity.Types;

public class StructuredAttrs
{
    public required string Root { get; set; }
    public required string System { get; set; }
    public required StructuredOutputs Outputs { get; set; }
    public required Dictionary<string, Configuration> Packages { get; set; }
}

public class StructuredOutputs
{
    public required string Out { get; set; }
    public string? Obj { get; set; }
    public string? Bin { get; set; }
    public string? Dev { get; set; }
    public string? Lib { get; set; }
}

public class Configuration
{
    const string NIX_STORE = "/nix/store/";

    public required string Name { get; set; }
    public string? Description { get; set; }
    public string? Repository { get; set; }
    public required string Version { get; set; }
    public required string Rev { get; set; }
    public required string Src { get; set; }
    public required List<string> Features { get; set; }
    public required Dependencies Dependencies { get; set; }

    public string? DependencyHash(string dependency)
    {
        if (dependency == "src")
        {
            return HashSubstring(Src);
        }

        foreach (var (name, library) in Dependencies.Libraries)
        {
            if (name == dependency)
            {
                return library.DrvPath.Substring(NIX_STORE.Length);
            }
        }

        foreach (var (name, dynamicIn) in Dependencies.Dynamic)
        {
            if (name == dependency)
            {
                return dynamicIn.DrvPath.Substring(NIX_STORE.Length);
            }
        }

        foreach (var (name, executable) in Dependencies.Executables)
        {
            if (name == dependency)
            {
                return executable.DrvPath.Substring(NIX_STORE.Length);
            }
        }

        return null;
    }

    private string HashSubstring(string path)
    {
        int pathLength = 0;
        while (path[NIX_STORE.Length + pathLength] != '/')
        {
            pathLength += 1;
        }

        return path.Substring(NIX_STORE.Length, pathLength);
    }
}

public class Dependencies
{
    public required Dictionary<string, ExecutableDependency> Executables { get; set; }
    public required Dictionary<string, LibraryDependency> Libraries { get; set; }
    public required Dictionary<string, LocalDependency> Local { get; set; }
    public required Dictionary<string, DynamicDependency> Dynamic { get; set; }
}

public class LocalDependency
{
    public required string Version { get; set; }
    public required List<string> Optionals { get; set; }
    public required Dictionary<string, List<string>> Features { get; set; }
}

public class DynamicDependency : LocalDependency
{
    public required string DrvPath { get; set; }
}

public class ResolvedDependency
{
    public required string Version { get; set; }
    public required List<string> Optionals { get; set; }
    public required Dictionary<string, List<string>> Features { get; set; }
    public required string DrvPath { get; set; }
    public required string Type { get; set; }
}

public class LibraryDependency : ResolvedDependency
{
    public required string LibPath { get; set; }
    public required string IncludePath { get; set; }
}

public class ExecutableDependency : ResolvedDependency
{
    public required string BinPath { get; set; }
}