using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.Data.Sqlite;

public class Database : IDisposable
{
    SqliteConnection connection;

    public Database(string databasePath)
    {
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

    // TODO: base64 hashes need to be JSON-friendly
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
                versions.Add(packageVersion, packageHash);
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
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            WriteIndented = true,
        };

        return JsonSerializer.Serialize(packages, serializeOptions);
    }

    public void WriteDatabase()
    {
        CreateDatabaseV1();

        // Testing does not require a strong password.
        AddAuthor("ArchercatNEO", "Password1234");
        AddAuthor("OENtacrehcrA", "4321drowssaP");

        // Testing does not require a real URL either.
        AddPackage("ArchercatNEO", "ffmpreg", "Awesome video encoder/decoder", "https://archercatneo.com/ffmpreg");
        AddPackage("ArchercatNEO", "dav1d", "dav1d is an av1 decoder", "https://archercatneo.com/dav1d");
        AddPackage("ArchercatNEO", "svt-av1", "AV1 encoder", "https://archercatneo.com/svt-av1");
        AddPackage("ArchercatNEO", "libx264", "H.264 encoder/decoder", "https://archercatneo.com/libx264");
        AddPackage("ArchercatNEO", "libx265", "H.265 encoder/decoder", "https://archercatneo.com/libx265");

        // DRY: Don't Repeat Yourself
        string[] packages = ["ffmpreg", "dav1d", "svt-av1", "libx264", "libx265"];
        foreach (string package in packages)
        {
            AddPackageVersion(package, "1.0.0");
            AddPackageVersion(package, "1.0.1");
            AddPackageVersion(package, "1.1.0");
            AddPackageVersion(package, "1.2.2");
            AddPackageVersion(package, "2.1.3");
            AddPackageVersion(package, "3.1.4");
        }
    }

    void CreateDatabaseV1()
    {
        using SqliteCommand createAuthors = connection.CreateCommand();
        createAuthors.CommandText = """
            CREATE TABLE Authors (
                UserID integer PRIMARY KEY,
                Username varchar(64),
                PasswordHash char(44),
                PasswordSalt char(44)
            );
        """;

        createAuthors.ExecuteNonQuery();

        using SqliteCommand createPackages = connection.CreateCommand();
        createPackages.CommandText = """
            CREATE TABLE Packages (
                PackageID integer PRIMARY KEY,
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
                PackageVersionID integer PRIMARY KEY,
                PackageID int,
                Version varchar(32),
                Hash char(44)
            );
        """;

        createPackagesVersions.ExecuteNonQuery();
    }

    public bool AuthorLogin(string username, string password)
    {
        Debug.Assert(username != null);
        Debug.Assert(password != null);

        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            SELECT PasswordHash, PasswordSalt
            FROM Authors
            WHERE Username = $username
        """;

        command.Parameters.AddWithValue("username", username);

        SqliteDataReader reader = command.ExecuteReader();
        if (!reader.Read())
        {
            Console.WriteLine("ERROR: no such author.");
            return false;
        }

        string passwordSalt = reader.GetString(0);
        string expectedHash = reader.GetString(1);

        byte[] passwordBytes = Encoding.ASCII.GetBytes(password + passwordSalt);
        byte[] hashBytes = SHA256.HashData(passwordBytes);
        string hashString = Convert.ToBase64String(hashBytes);

        return expectedHash == hashString;
    }

    public void AddAuthor(string username, string password)
    {
        Debug.Assert(username != null);
        Debug.Assert(password != null);

        // TODO: should salt generation be any better?
        byte[] passwordSalt = new byte[32];
        Random.Shared.NextBytes(passwordSalt);
        string saltString = Convert.ToBase64String(passwordSalt);

        byte[] passwordBytes = Encoding.ASCII.GetBytes(password + saltString);
        byte[] hashBytes = SHA256.HashData(passwordBytes);
        string hashString = Convert.ToBase64String(hashBytes);

        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO Authors
            VALUES(NULL, $username, $passwordHash, $passwordSalt);
        """;

        command.Parameters.AddWithValue("username", username);
        command.Parameters.AddWithValue("passwordHash", hashString);
        command.Parameters.AddWithValue("passwordSalt", saltString);

        command.ExecuteNonQuery();
    }

    public bool AddPackage(string username, string packageName, string description, string url)
    {
        // TODO: can this be combined into a single query?
        using SqliteCommand useridQuery = connection.CreateCommand();
        useridQuery.CommandText = """
            SELECT UserID
            FROM Authors
            WHERE Username = $username
        """;

        useridQuery.Parameters.AddWithValue("username", username);

        SqliteDataReader reader = useridQuery.ExecuteReader();
        if (!reader.Read())
        {
            Console.WriteLine("ERROR: no such author.");
            return false;
        }

        int userId = reader.GetInt32(0);

        using SqliteCommand insertQuery = connection.CreateCommand();
        insertQuery.CommandText = """
            INSERT INTO Packages
            VALUES(NULL, $userId, $packageName, $packageDescription, $url);
        """;

        insertQuery.Parameters.AddWithValue("userId", userId);
        insertQuery.Parameters.AddWithValue("packageName", packageName);
        insertQuery.Parameters.AddWithValue("packageDescription", description);
        insertQuery.Parameters.AddWithValue("url", url);

        insertQuery.ExecuteNonQuery();

        return true;
    }

    public bool AddPackageVersion(string packageName, string packageVersion)
    {
        // TODO: can this be combined into a single query?
        using SqliteCommand packageidQuery = connection.CreateCommand();
        packageidQuery.CommandText = """
            SELECT PackageID
            FROM Packages
            WHERE PackageName = $name
        """;

        packageidQuery.Parameters.AddWithValue("name", packageName);

        SqliteDataReader reader = packageidQuery.ExecuteReader();
        if (!reader.Read())
        {
            Console.WriteLine("ERROR: no such package.");
            return false;
        }

        int packageId = reader.GetInt32(0);

        // TODO: obtain from hashing pkg src (Blake 3 hashing?)
        byte[] hashBytes = new byte[32];
        Random.Shared.NextBytes(hashBytes);
        string hashString = Convert.ToBase64String(hashBytes);

        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO PackageVersions
            VALUES(NULL, $packageId, $packageVersion, $hash);
        """;

        command.Parameters.AddWithValue("packageId", packageId);
        command.Parameters.AddWithValue("packageVersion", packageVersion);
        command.Parameters.AddWithValue("hash", hashString);

        command.ExecuteNonQuery();

        return true;
    }
}
