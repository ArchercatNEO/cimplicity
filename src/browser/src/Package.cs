namespace Cimplicity.Browser;

public class Package
{
    public required string Src { get; set; }
    public required Dictionary<string, PackageVersion> Versions { get; set; }
}

public class PackageVersion
{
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

public class PackagePublish : PackageVersionPublish
{
    public required string Url;
    public required string Description;
}

public class PackageVersionPublish
{
    public required int SessionToken;
    public required string Name;
    public required string Version;
    public required string Hash;
    public required List<string> Features;
    public required List<Dependency> Dependencies;
}
