namespace Cimplicity.Types;

public class Package
{
    public required string Src { get; set; }
    public required Dictionary<string, PackageVersion> Versions { get; set; }
}

public class PackageVersion
{
    public required string Revision { get; set; }
    public required string Hash { get; set; }
    public required List<string> Features { get; set; }
    public required List<Dependency> Dependencies { get; set; }
}

public class Dependency
{
    public required string Name;
    public required string Version;
    public required List<string> Optionals;
    public required Dictionary<string, List<string>> Features;
}

public class PackageMetadata
{
    public required string Name { get; set; }
    public required string Repository { get; set; }
    public string? Summary { get; set; }
    public required string Version { get; set; }
    public required string Revision { get; set; }
    public required string Hash { get; set; }
    public required List<string> Features { get; set; }
    public required List<Dependency> Dependencies { get; set; }
}
