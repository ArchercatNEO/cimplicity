namespace Cimplicity.Types;

public interface IRepository
{
    string? Register(string username, string password);
    void Login(string username, string password);

    Dictionary<string, Package>? GetPackages();
}