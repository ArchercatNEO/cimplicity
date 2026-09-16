using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;

public class Database : IDisposable
{
    SqliteConnection connection;

    public Database(string databasePath)
    {
        Console.WriteLine(databasePath);
        connection = new SqliteConnection($"Filename={databasePath}");
        connection.Open();
    }

    ~Database()
    {
        // TODO: dispose the connection
    }

    public void Dispose()
    {
        connection.Close();
        connection.Dispose();
    }

    public string DumpPackages()
    {
        using SqliteCommand selectPackages = connection.CreateCommand();
        selectPackages.CommandText = """
            SELECT PackageName, Version, Hash
            FROM Packages, PackageVersions
            WHERE Packages.PackageId = PackageVersions.PackageId
        """;

        // TODO: store more metadata than the hash
        Dictionary<string, Dictionary<string, string>> packages = new();
        using SqliteDataReader reader = selectPackages.ExecuteReader();
        while (reader.Read())
        {
            string packageName = reader.GetString(0);
            string packageVersion = reader.GetString(1);
            string packageHash = reader.GetString(2);

            Dictionary<string, string>? versions;
            if (packages.TryGetValue(packageName, out versions))
            {
                versions.Add(packageName, packageHash);
            }
            else
            {
                versions = new();
                versions.Add(packageVersion, packageHash);

                packages.Add(packageName, versions);
            }
        }

        JsonSerializerOptions serializeOptions = new()
        {
            WriteIndented = true
        };

        return JsonSerializer.Serialize(packages, serializeOptions);
    }

    public void WriteDatabase()
    {
        CreateDatabaseV1();

        // Testing does not require a strong password.
        AddAuthor("ArchercatNEO", "Password1234");

        // Testing does not require a real URL either.
        AddPackage("ArchercatNEO", "ffmpreg", "Awesome video encoder/decoder", "https://archercatneo.com/ffmpreg");

        // DRY: Don't Repeat Yourself
        AddPackageVersion("ffmpreg", "1.0.0");
    }

    void CreateDatabaseV1()
    {
        using SqliteCommand createAuthors = connection.CreateCommand();
        createAuthors.CommandText = """
            CREATE TABLE Authors (
                UserID int PRIMARY KEY,
                Username varchar(64),
                PasswordHash char(44),
                PasswordSalt char(44)
            );
        """;

        createAuthors.ExecuteNonQuery();

        using SqliteCommand createPackages = connection.CreateCommand();
        createPackages.CommandText = """
            CREATE TABLE Packages (
                PackageID int PRIMARY KEY,
                UserID int,
                PackageName varchar(64),
                PackageDescription text,
                Url varchar(256)
            );
        """;

        createPackages.ExecuteNonQuery();

        using SqliteCommand createPackagesVersions = connection.CreateCommand();
        createPackagesVersions.CommandText = """
            CREATE TABLE PackageVersions (
                PackageVersionID int PRIMARY KEY,
                PackageID int,
                Version varchar(32),
                Hash char(44)
            );
        """;

        createPackagesVersions.ExecuteNonQuery();
    }

    void AddAuthor(string username, string password)
    {
        // TODO: autoincrement
        int userId = 0;

        // TODO: should salt generation be any better?
        byte[] passwordSalt = new byte[32];
        Random.Shared.NextBytes(passwordSalt);
        string saltString = Convert.ToBase64String(passwordSalt);

        byte[] passwordBytes = Encoding.ASCII.GetBytes(password);
        byte[] hashBytes = SHA256.HashData(passwordBytes);
        string hashString = Convert.ToBase64String(hashBytes);

        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO Authors
            VALUES($userId, $username, $passwordHash, $passwordSalt);
        """;

        command.Parameters.AddWithValue("userId", userId);
        command.Parameters.AddWithValue("username", username);
        command.Parameters.AddWithValue("passwordHash", hashString);
        command.Parameters.AddWithValue("passwordSalt", saltString);

        command.ExecuteNonQuery();
    }

    void AddPackage(string username, string packageName, string description, string url)
    {
        // TODO: find from database (or anywhere)
        int userId = 0;

        // TODO: autoincrement
        int packageId = 0;

        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO Packages
            VALUES($userId, $packageId, $packageName, $packageDescription, $url);
        """;

        command.Parameters.AddWithValue("userId", userId);
        command.Parameters.AddWithValue("packageId", packageId);
        command.Parameters.AddWithValue("packageName", packageName);
        command.Parameters.AddWithValue("packageDescription", description);
        command.Parameters.AddWithValue("url", url);

        command.ExecuteNonQuery();
    }

    void AddPackageVersion(string packageName, string packageVersion)
    {
        // TODO: autoincrement
        int packageVersionId = 0;

        // TODO: obtain from somewhere
        int packageId = 0;

        // TODO: obtain from hashing pkg src (Blake 3 hashing?)
        byte[] hashBytes = new byte[32];
        Random.Shared.NextBytes(hashBytes);
        string hashString = Convert.ToBase64String(hashBytes);

        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO PackageVersions
            VALUES($packageVersionId, $packageId, $packageVersion, $hash);
        """;

        command.Parameters.AddWithValue("packageVersionId", packageVersionId);
        command.Parameters.AddWithValue("packageId", packageId);
        command.Parameters.AddWithValue("packageVersion", packageVersion);
        command.Parameters.AddWithValue("hash", hashString);

        command.ExecuteNonQuery();
    }
}