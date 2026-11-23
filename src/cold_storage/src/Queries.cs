using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using Cimplicity.Types;
using Microsoft.Data.Sqlite;

namespace ColdStorage;

public class AuthorCommands
{
    private SqliteCommand insertCommand;
    private SqliteParameter insertUsername;
    private SqliteParameter insertPasswordHash;
    private SqliteParameter insertPasswordSalt;
    private SqliteCommand selectCommand;
    private SqliteParameter selectUsername;

    public AuthorCommands(SqliteConnection connection)
    {
        insertCommand = connection.CreateCommand();
        insertCommand.CommandText = """
            INSERT INTO Authors
            VALUES(NULL, $username, $passwordHash, $passwordSalt);
        """;

        insertUsername = insertCommand.CreateParameter();
        insertUsername.ParameterName = "username";
        insertCommand.Parameters.Add(insertUsername);

        insertPasswordHash = insertCommand.CreateParameter();
        insertPasswordHash.ParameterName = "passwordHash";
        insertCommand.Parameters.Add(insertPasswordHash);

        insertPasswordSalt = insertCommand.CreateParameter();
        insertPasswordSalt.ParameterName = "passwordSalt";
        insertCommand.Parameters.Add(insertPasswordSalt);

        selectCommand = connection.CreateCommand();
        selectCommand.CommandText = """
            SELECT PasswordHash, PasswordSalt
            FROM Authors
            WHERE Username = $username;
        """;

        selectUsername = selectCommand.CreateParameter();
        selectUsername.ParameterName = "username";
        selectCommand.Parameters.Add(selectUsername);
    }

    public Error Insert(string username, string password)
    {
        Debug.Assert(username != null);
        Debug.Assert(password != null);

        // TODO: should salt generation be any better?
        byte[] passwordSalt = new byte[32];
        Random.Shared.NextBytes(passwordSalt);
        string saltString = Convert.ToBase64String(passwordSalt);

        // TODO: better algorithm than SHA256 (Argon2?)
        byte[] passwordBytes = Encoding.ASCII.GetBytes(password + saltString);
        byte[] hashBytes = SHA256.HashData(passwordBytes);
        string hashString = Convert.ToBase64String(hashBytes);

        insertUsername.Value = username;
        insertPasswordHash.Value = hashString;
        insertPasswordSalt.Value = saltString;

        try
        {
            insertCommand.ExecuteNonQuery();
        }
        catch (Exception e)
        {
            Console.Error.WriteLine(e.Message);
            Console.Error.WriteLine(e.StackTrace);
            // TODO: better error?
            return Error.NoSuchUser;
        }

        return Error.Ok;
    }

    public Error Login(string username, string password, out bool success)
    {
        Debug.Assert(username != null);
        Debug.Assert(password != null);

        selectUsername.Value = username;

        SqliteDataReader reader = selectCommand.ExecuteReader();
        if (!reader.Read())
        {
            success = false;
            return Error.NoSuchUser;
        }

        string expectedHash = reader.GetString(0);
        string passwordSalt = reader.GetString(1);

        byte[] passwordBytes = Encoding.ASCII.GetBytes(password + passwordSalt);
        byte[] hashBytes = SHA256.HashData(passwordBytes);
        string hashString = Convert.ToBase64String(hashBytes);

        success = expectedHash == hashString;
        return Error.Ok;
    }

    public Error GetId(string username)
    {
        return Error.Ok;
    }
}

public class PackageCommands
{
    private SqliteCommand command;
    private SqliteParameter userId;
    private SqliteParameter packageName;
    private SqliteParameter packageDescription;
    private SqliteParameter url;
    private SqliteCommand selectCommand;

    public PackageCommands(SqliteConnection connection)
    {
        command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO Packages
            VALUES(NULL, $userId, $packageName, $packageDescription, $url);
        """;

        userId = command.CreateParameter();
        userId.ParameterName = "userId";
        command.Parameters.Add(userId);

        packageName = command.CreateParameter();
        packageName.ParameterName = "packageName";
        command.Parameters.Add(packageName);

        packageDescription = command.CreateParameter();
        packageDescription.ParameterName = "packageDescription";
        command.Parameters.Add(packageDescription);

        url = command.CreateParameter();
        url.ParameterName = "url";
        command.Parameters.Add(url);

        selectCommand = connection.CreateCommand();
        selectCommand.CommandText = """
            SELECT PackageID, UserID, PackageName, PackageDescription, Url
            FROM Packages
        """;
    }

    public Error Insert(int userId, PackagePublish package)
    {
        this.userId.Value = userId;
        this.packageName.Value = package.Name;
        this.packageDescription.Value = package.Description;
        this.url.Value = package.Url;

        try
        {
            command.ExecuteNonQuery();
        }
        catch (Exception e)
        {
            Console.Error.WriteLine(e.Message);
            Console.Error.WriteLine(e.StackTrace);
            return Error.NoSuchPackage;
        }

        return Error.Ok;
    }

    public struct Package
    {
        public int id;
        public int userId;
        public string name;
        public string description;
        public string url;
    }

    public List<Package>? GetPackages()
    {
        SqliteDataReader reader;
        try
        {
            reader = selectCommand.ExecuteReader();
        }
        catch (Exception e)
        {
            Console.Error.WriteLine($"ERROR: {e.Message}");
            return null;
        }

        List<Package> packages = new();
        while (reader.Read())
        {
            Package package = new();
            package.id = reader.GetInt32(0);
            package.userId = reader.GetInt32(1);
            package.name = reader.GetString(2);
            package.description = reader.GetString(3);
            package.url = reader.GetString(4);
            packages.Add(package);
        }

        reader.Close();

        return packages;
    }
}

public class PackageVersionCommands
{
    private SqliteCommand _selectCommand;
    private SqliteParameter _selectPackageId;

    public PackageVersionCommands(SqliteConnection connection)
    {
        _selectCommand = connection.CreateCommand();
        _selectCommand.CommandText = """
            SELECT PackageVersionID, Version, Hash
            FROM PackageVersions
            WHERE PackageVersions.PackageID = $packageId
        """;

        _selectPackageId = _selectCommand.CreateParameter();
        _selectPackageId.ParameterName = "packageId";
        _selectCommand.Parameters.Add(_selectPackageId);
    }

    public struct PackageVersion
    {
        public int id;
        public string version;
        public string hash;
    }

    public List<PackageVersion>? GetVersions(int packageId)
    {
        _selectPackageId.Value = packageId;

        SqliteDataReader reader;
        try
        {
            reader = _selectCommand.ExecuteReader();
        }
        catch (Exception e)
        {
            Console.Error.WriteLine($"ERROR: PackageVersionCommands::GetVersions: {e.Message}");
            return null;
        }

        List<PackageVersion> versions = new();
        while (reader.Read())
        {
            PackageVersion version = new();
            version.id = reader.GetInt32(0);
            version.version = reader.GetString(1);
            version.hash = reader.GetString(2);
            versions.Add(version);
        }

        reader.Close();

        return versions;
    }
}

public class PackageFeatureCommands
{
    private SqliteCommand _selectCommand;
    private SqliteParameter _selectPackageId;

    public PackageFeatureCommands(SqliteConnection connection)
    {
        _selectCommand = connection.CreateCommand();
        _selectCommand.CommandText = """
            SELECT PackageFeatureID, FeatureName
            FROM PackageFeatures
            WHERE PackageFeatures.PackageVersionID = $packageId
        """;

        _selectPackageId = _selectCommand.CreateParameter();
        _selectPackageId.ParameterName = "packageId";
        _selectCommand.Parameters.Add(_selectPackageId);
    }

    public struct Feature
    {
        public int id;
        public string name;
    }

    public List<Feature>? GetFeatures(int packageVersionId)
    {
        _selectPackageId.Value = packageVersionId;

        SqliteDataReader reader;
        try
        {
            reader = _selectCommand.ExecuteReader();
        }
        catch (Exception e)
        {
            Console.Error.WriteLine($"ERROR: PackageFeatureCommands::GetFeatures: {e.Message}");
            return null;
        }

        List<Feature> features = new();
        while (reader.Read())
        {
            Feature feature = new();
            feature.id = reader.GetInt32(0);
            feature.name = reader.GetString(1);
            features.Add(feature);
        }

        reader.Close();

        return features;
    }
}

public class PackageDepedencyCommands
{
    private SqliteCommand _selectCommand;
    private SqliteParameter _selectPackageId;

    public PackageDepedencyCommands(SqliteConnection connection)
    {
        _selectCommand = connection.CreateCommand();
        _selectCommand.CommandText = """
            SELECT PackagePairID, DependencyVersionID, Packages.PackageName, PackageVersions.Version
            FROM PackageDependencies, PackageVersions, Packages
            WHERE Packages.PackageID = PackageVersions.PackageID
            AND PackageVersions.PackageVersionID = PackageDependencies.DependencyVersionID
            AND PackageDependencies.PackageVersionID = $packageId
        """;

        _selectPackageId = _selectCommand.CreateParameter();
        _selectPackageId.ParameterName = "packageId";
        _selectCommand.Parameters.Add(_selectPackageId);
    }

    public struct Dependency
    {
        public int id;
        public int pairId;
        public string name;
        public string version;
    }

    public List<Dependency>? GetDependencies(int packageId)
    {
        _selectPackageId.Value = packageId;

        SqliteDataReader reader;
        try
        {
            reader = _selectCommand.ExecuteReader();
        }
        catch (Exception e)
        {
            Console.Error.WriteLine($"ERROR: PackageDepedencyCommands::GetDependencies: {e.Message}");
            return null;
        }

        List<Dependency> dependencies = new();
        while (reader.Read())
        {
            Dependency dependency = new();
            dependency.pairId = reader.GetInt32(0); // The PairId is the primary key.
            dependency.id = reader.GetInt32(1);
            dependency.name = reader.GetString(2);
            dependency.version = reader.GetString(3);
            dependencies.Add(dependency);
        }

        reader.Close();

        return dependencies;
    }
}

public class PackageOptionalsCommands
{
    private SqliteCommand _selectCommand;
    private SqliteParameter _selectPackagePair;

    public PackageOptionalsCommands(SqliteConnection connection)
    {
        _selectCommand = connection.CreateCommand();
        _selectCommand.CommandText = """
            SELECT PackageFeatures.FeatureName
            FROM PackageDependencyOptionals, PackageFeatures
            WHERE PackageFeatures.PackageFeatureID = PackageDependencyOptionals.FeatureID
            AND PackageDependencyOptionals.PackagePairId = $packagePair
        """;

        _selectPackagePair = _selectCommand.CreateParameter();
        _selectPackagePair.ParameterName = "packagePair";
        _selectCommand.Parameters.Add(_selectPackagePair);
    }

    public struct Optional
    {
        public string feature;
    }

    public List<Optional>? GetOptionals(int packagePair)
    {
        _selectPackagePair.Value = packagePair;

        SqliteDataReader reader;
        try
        {
            reader = _selectCommand.ExecuteReader();
        }
        catch (Exception e)
        {
            Console.Error.WriteLine($"ERROR: PackageOptionalsCommands::GetOptionals: {e.Message}");
            return null;
        }

        List<Optional> optionals = new();
        while (reader.Read())
        {
            Optional optional = new();
            optional.feature = reader.GetString(0);
            optionals.Add(optional);
        }

        reader.Close();

        return optionals;
    }
}