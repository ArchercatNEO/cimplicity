namespace Cimplicity.Types;

public interface IRepository
{
    Dictionary<string, Package>? GetPackages();

    string Register(string username, string password);
    string Login(string username, string password);

    void PublishV1(string token, PackageMetadata metadata);
}