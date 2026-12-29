using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using Cimplicity.Types;
using Microsoft.Data.Sqlite;

namespace Cimplicity.Server;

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
            VALUES(NULL, $username, $passwordHash, $passwordSalt)
            RETURNING UserID;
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
            SELECT UserID, PasswordHash, PasswordSalt
            FROM Authors
            WHERE Username = $username;
        """;

        selectUsername = selectCommand.CreateParameter();
        selectUsername.ParameterName = "username";
        selectCommand.Parameters.Add(selectUsername);
    }

    public void BeginTransaction(SqliteTransaction transaction)
    {
        insertCommand.Transaction = transaction;
        selectCommand.Transaction = transaction;
    }

    public void EndTransaction()
    {
        insertCommand.Transaction = null;
        selectCommand.Transaction = null;
    }

    public struct User
    {
        public int userId;
        public string passwordHash;
        public string passwordSalt;
    }

    public User? GetUser(string username)
    {
        selectUsername.Value = username;

        SqliteDataReader reader = selectCommand.ExecuteReader();
        if (!reader.Read())
        {
            reader.Close();
            return null;
        }

        User user;
        user.userId = reader.GetInt32(0);
        user.passwordHash = reader.GetString(1);
        user.passwordSalt = reader.GetString(2);
        reader.Close();

        return user;
    }

    public int Insert(string username, string password)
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

        SqliteDataReader reader;
        try
        {
            reader = insertCommand.ExecuteReader();
        }
        catch (Exception e)
        {
            Console.Error.WriteLine(e.Message);
            Console.Error.WriteLine(e.StackTrace);
            // TODO: better error?
            return -1;
        }

        reader.Read();
        int userId = reader.GetInt32(0);
        reader.Close();

        return userId;
    }

    public bool CompareHash(string plaintextPassword, string passwordHash, string passwordSalt)
    {
        byte[] passwordBytes = Encoding.ASCII.GetBytes(plaintextPassword + passwordSalt);
        byte[] hashBytes = SHA256.HashData(passwordBytes);
        string hashString = Convert.ToBase64String(hashBytes);
        return hashString == passwordHash;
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
    private SqliteCommand _queryCommand;
    private SqliteParameter _queryPackageName;
    private SqliteCommand _updateCommand;
    private SqliteParameter _updatePackageId;
    private SqliteParameter _updatePackageSummary;
    private SqliteParameter _updatePackageRepository;

    public PackageCommands(SqliteConnection connection)
    {
        command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO Packages
            VALUES(NULL, $userId, $packageName, $packageDescription, $url)
            RETURNING PackageID;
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

        _queryCommand = connection.CreateCommand();
        _queryCommand.CommandText = """
            SELECT PackageID, UserID, PackageName, PackageDescription, Url
            FROM Packages
            WHERE PackageName = $packageName
        """;

        _queryPackageName = _queryCommand.CreateParameter();
        _queryPackageName.ParameterName = "packageName";
        _queryCommand.Parameters.Add(_queryPackageName);

        _updateCommand = connection.CreateCommand();
        _updateCommand.CommandText = """
            UPDATE Packages
            SET PackageDescription = $packageSummary, Url = $packageRepository
            WHERE PackageID = $packageId; 
        """;

        _updatePackageId = _updateCommand.CreateParameter();
        _updatePackageId.ParameterName = "packageId";
        _updateCommand.Parameters.Add(_updatePackageId);

        _updatePackageSummary = _updateCommand.CreateParameter();
        _updatePackageSummary.ParameterName = "packageSummary";
        _updateCommand.Parameters.Add(_updatePackageSummary);

        _updatePackageRepository = _updateCommand.CreateParameter();
        _updatePackageRepository.ParameterName = "packageRepository";
        _updateCommand.Parameters.Add(_updatePackageRepository);
    }

    public void BeginTransaction(SqliteTransaction transaction)
    {
        command.Transaction = transaction;
        selectCommand.Transaction = transaction;
        _queryCommand.Transaction = transaction;
        _updateCommand.Transaction = transaction;
    }

    public void EndTransaction()
    {
        command.Transaction = null;
        selectCommand.Transaction = null;
        _queryCommand.Transaction = null;
        _updateCommand.Transaction = null;
    }

    public int Insert(int userId, PackageMetadata package)
    {
        this.userId.Value = userId;
        this.packageName.Value = package.Name;
        this.packageDescription.Value = package.Summary;
        this.url.Value = package.Repository;

        SqliteDataReader reader;
        try
        {
            reader = command.ExecuteReader();
        }
        catch (Exception e)
        {
            Console.Error.WriteLine($"ERROR: PackageCommands::Insert: {e.Message}");
            throw new ColdStorageException(HttpStatusCode.InternalServerError, "Internal Server Error", e);
        }

        reader.Read();
        int packageId = reader.GetInt32(0);
        reader.Close();

        return packageId;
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

    public bool TryGetPackage(string name, out Package package)
    {
        _queryPackageName.Value = name;

        SqliteDataReader reader;
        try
        {
            reader = _queryCommand.ExecuteReader();
        }
        catch (Exception e)
        {
            Console.Error.WriteLine($"ERROR: PackageCommands::TryGetPackage: {e.Message}");
            package = new();
            return false;
        }

        if (!reader.Read())
        {
            reader.Close();
            package = new();
            return false;
        }

        package = new();
        package.id = reader.GetInt32(0);
        package.userId = reader.GetInt32(1);
        package.name = reader.GetString(2);
        package.description = reader.GetString(3);
        package.url = reader.GetString(4);

        reader.Close();

        return true;
    }

    public void UpdatePackage(Package package)
    {
        _updatePackageId.Value = package.id;
        _updatePackageSummary.Value = package.description;
        _updatePackageRepository.Value = package.url;

        _updateCommand.ExecuteNonQuery();
    }
}

public class PackageVersionCommands
{
    private SqliteCommand _selectCommand;
    private SqliteParameter _selectPackageId;
    private SqliteCommand _insertCommand;
    private SqliteParameter _insertPackageId;
    private SqliteParameter _insertPackageVersion;
    private SqliteParameter _insertPackageRevision;
    private SqliteParameter _insertPackageHash;

    public PackageVersionCommands(SqliteConnection connection)
    {
        _selectCommand = connection.CreateCommand();
        _selectCommand.CommandText = """
            SELECT PackageVersionID, Version, Revision, Hash
            FROM PackageVersions
            WHERE PackageVersions.PackageID = $packageId;
        """;

        _selectPackageId = _selectCommand.CreateParameter();
        _selectPackageId.ParameterName = "packageId";
        _selectCommand.Parameters.Add(_selectPackageId);

        _insertCommand = connection.CreateCommand();
        _insertCommand.CommandText = """
            INSERT INTO PackageVersions
            VALUES (NULL, $packageId, $packageVersion, $packageRevision, $packageHash)
            RETURNING PackageVersionID;
        """;

        _insertPackageId = _insertCommand.CreateParameter();
        _insertPackageId.ParameterName = "packageId";
        _insertCommand.Parameters.Add(_insertPackageId);

        _insertPackageVersion = _insertCommand.CreateParameter();
        _insertPackageVersion.ParameterName = "packageVersion";
        _insertCommand.Parameters.Add(_insertPackageVersion);

        _insertPackageRevision = _insertCommand.CreateParameter();
        _insertPackageRevision.ParameterName = "packageRevision";
        _insertCommand.Parameters.Add(_insertPackageRevision);

        _insertPackageHash = _insertCommand.CreateParameter();
        _insertPackageHash.ParameterName = "packageHash";
        _insertCommand.Parameters.Add(_insertPackageHash);
    }

    public void BeginTransaction(SqliteTransaction transaction)
    {
        _selectCommand.Transaction = transaction;
        _insertCommand.Transaction = transaction;
    }

    public void EndTransaction()
    {
        _selectCommand.Transaction = null;
        _insertCommand.Transaction = null;
    }

    public struct PackageVersion
    {
        public int id;
        public string version;
        public string revision;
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
            version.revision = reader.GetString(2);
            version.hash = reader.GetString(3);
            versions.Add(version);
        }

        reader.Close();

        return versions;
    }

    public int InsertPackage(int packageId, PackageMetadata package)
    {
        _insertPackageId.Value = packageId;
        _insertPackageVersion.Value = package.Version;
        _insertPackageRevision.Value = package.Revision;
        _insertPackageHash.Value = package.Hash;

        SqliteDataReader reader;
        try
        {
            reader = _insertCommand.ExecuteReader();
        }
        catch (Exception e)
        {
            Console.Error.WriteLine($"ERROR: PackageVersionCommands::InsertPackage: {e.Message}");
            return -1;
        }

        reader.Read();
        int packageVersionId = reader.GetInt32(0);
        reader.Close();

        return packageVersionId;
    }
}

public class PackageFeatureCommands
{
    private SqliteCommand _selectCommand;
    private SqliteParameter _selectPackageId;
    private SqliteCommand _insertCommand;
    private SqliteParameter _insertPackageId;
    private SqliteParameter _insertFeatureName;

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

        _insertCommand = connection.CreateCommand();
        _insertCommand.CommandText = """
            INSERT INTO PackageFeatures
            VALUES (NULL, $packageId, $featureName)
            RETURNING PackageFeatureID;
        """;

        _insertPackageId = _insertCommand.CreateParameter();
        _insertPackageId.ParameterName = "packageId";
        _insertCommand.Parameters.Add(_insertPackageId);

        _insertFeatureName = _insertCommand.CreateParameter();
        _insertFeatureName.ParameterName = "featureName";
        _insertCommand.Parameters.Add(_insertFeatureName);
    }

    public void BeginTransaction(SqliteTransaction transaction)
    {
        _selectCommand.Transaction = transaction;
        _insertCommand.Transaction = transaction;
    }

    public void EndTransaction()
    {
        _selectCommand.Transaction = null;
        _insertCommand.Transaction = null;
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

    public List<int> InsertFeatures(int packageId, PackageMetadata package)
    {
        _insertPackageId.Value = packageId;

        List<int> featureIds = new();
        foreach (string feature in package.Features)
        {
            _insertFeatureName.Value = feature;

            SqliteDataReader reader;
            try
            {
                reader = _insertCommand.ExecuteReader();
            }
            catch (Exception e)
            {
                Console.Error.WriteLine($"ERROR: PackageFeatureCommands::InsertFeatures: {e.Message}");
                break;
            }

            reader.Read();
            int featureId = reader.GetInt32(0);
            featureIds.Add(featureId);
            reader.Close();
        }

        return featureIds;
    }
}

public class PackageDepedencyCommands
{
    private SqliteCommand _selectCommand;
    private SqliteParameter _selectPackageId;
    private SqliteCommand _insertCommand;
    private SqliteParameter _insertPackageId;
    private SqliteParameter _insertDependencyName;
    private SqliteParameter _insertDependencyVersions;

    public PackageDepedencyCommands(SqliteConnection connection)
    {
        _selectCommand = connection.CreateCommand();
        _selectCommand.CommandText = """
            SELECT DependencyPairID, PackageVersionID, Packages.PackageName, DependencyVersions
            FROM PackageDependenciesV2, Packages
            WHERE Packages.PackageID = PackageDependenciesV2.DependencyID
            AND PackageDependenciesV2.PackageVersionID = $packageId
        """;

        _selectPackageId = _selectCommand.CreateParameter();
        _selectPackageId.ParameterName = "packageId";
        _selectCommand.Parameters.Add(_selectPackageId);

        _insertCommand = connection.CreateCommand();
        _insertCommand.CommandText = """
            INSERT INTO PackageDependenciesV2
            SELECT NULL, $packageId, PackageID, $dependencyVersions
            FROM Packages
            WHERE PackageName = $dependencyName;

            SELECT PackageDependenciesV2.DependencyPairID
            FROM PackageDependenciesV2, Packages
            WHERE PackageDependenciesV2.PackageVersionID = $packageId
            AND PackageDependenciesV2.DependencyID = Packages.PackageID
            AND Packages.PackageName = $dependencyName;
        """;

        _insertPackageId = _insertCommand.CreateParameter();
        _insertPackageId.ParameterName = "packageId";
        _insertCommand.Parameters.Add(_insertPackageId);

        _insertDependencyName = _insertCommand.CreateParameter();
        _insertDependencyName.ParameterName = "dependencyName";
        _insertCommand.Parameters.Add(_insertDependencyName);

        _insertDependencyVersions = _insertCommand.CreateParameter();
        _insertDependencyVersions.ParameterName = "dependencyVersions";
        _insertCommand.Parameters.Add(_insertDependencyVersions);
    }

    public void BeginTransaction(SqliteTransaction transaction)
    {
        _selectCommand.Transaction = transaction;
        _insertCommand.Transaction = transaction;
    }

    public void EndTransaction()
    {
        _selectCommand.Transaction = null;
        _insertCommand.Transaction = null;
    }

    public struct Dependency
    {
        public int pairId;
        public int parentId;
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
            dependency.pairId = reader.GetInt32(0);
            dependency.parentId = reader.GetInt32(1);
            dependency.name = reader.GetString(2);
            dependency.version = reader.GetString(3);
            dependencies.Add(dependency);
        }

        reader.Close();

        return dependencies;
    }

    public List<int> InsertDependencies(int packageId, PackageMetadata package)
    {
        _insertPackageId.Value = packageId;

        List<int> dependencyIds = new();
        foreach (var dependency in package.Dependencies)
        {
            _insertDependencyName.Value = dependency.Name;
            _insertDependencyVersions.Value = dependency.Version;

            SqliteDataReader reader;
            try
            {
                reader = _insertCommand.ExecuteReader();
            }
            catch (Exception e)
            {
                Console.Error.WriteLine($"ERROR: PackageDepedencyCommands::InsertDependencies: {e.Message}");
                return new();
            }

            reader.Read();
            int dependencyId = reader.GetInt32(0);
            reader.Close();
            dependencyIds.Add(dependencyId);
        }

        return dependencyIds;
    }
}

public class PackageOptionalsCommands
{
    private SqliteCommand _selectCommand;
    private SqliteParameter _selectPackagePair;
    private SqliteCommand _insertCommand;
    private SqliteParameter _insertPackagePairId;
    private SqliteParameter _insertPackageFeature;

    public PackageOptionalsCommands(SqliteConnection connection)
    {
        _selectCommand = connection.CreateCommand();
        _selectCommand.CommandText = """
            SELECT PackageFeatures.FeatureName
            FROM PackageDependencyOptionalsV2, PackageFeatures
            WHERE PackageFeatures.PackageFeatureID = PackageDependencyOptionalsV2.PackageFeatureID
            AND PackageDependencyOptionalsV2.DependencyPairID = $packagePair
        """;

        _selectPackagePair = _selectCommand.CreateParameter();
        _selectPackagePair.ParameterName = "packagePair";
        _selectCommand.Parameters.Add(_selectPackagePair);

        _insertCommand = connection.CreateCommand();
        _insertCommand.CommandText = """
            INSERT INTO PackageDependencyOptionalsV2
            SELECT NULL, $packagePair, PackageFeatures.PackageFeatureID
            FROM PackageDependenciesV2, PackageFeatures
            WHERE PackageDependenciesV2.DependencyPairID = $packagePair
            AND PackageDependenciesV2.PackageVersionID = PackageFeatures.PackageVersionID
            AND PackageFeatures.FeatureName = $featureName
            RETURNING DependencyOptionalID;
        """;

        _insertPackagePairId = _insertCommand.CreateParameter();
        _insertPackagePairId.ParameterName = "packagePair";
        _insertCommand.Parameters.Add(_insertPackagePairId);

        _insertPackageFeature = _insertCommand.CreateParameter();
        _insertPackageFeature.ParameterName = "featureName";
        _insertCommand.Parameters.Add(_insertPackageFeature);
    }

    public void BeginTransaction(SqliteTransaction transaction)
    {
        _selectCommand.Transaction = transaction;
        _insertCommand.Transaction = transaction;
    }

    public void EndTransaction()
    {
        _selectCommand.Transaction = null;
        _insertCommand.Transaction = null;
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

    public List<int> InsertOptionals(int packagePair, Dependency dependency)
    {
        _insertPackagePairId.Value = packagePair;

        List<int> optionalIds = new();
        foreach (string feature in dependency.Optionals)
        {
            _insertPackageFeature.Value = feature;

            SqliteDataReader reader;
            try
            {
                reader = _insertCommand.ExecuteReader();
            }
            catch (Exception e)
            {
                Console.Error.WriteLine($"ERROR: PackageOptionalsCommands::InsertOptionals: {e.Message}");
                return new();
            }

            reader.Read();
            int optionalId = reader.GetInt32(0);
            reader.Close();
            optionalIds.Add(optionalId);
        }

        return optionalIds;
    }
}

public class PackageDepedencyFeatureCommands
{
    private SqliteCommand _selectFeaturesCommand;
    private SqliteParameter _selectFeaturesPairId;
    private SqliteCommand _selectOptionalsCommand;
    private SqliteParameter _selectOptionalsDependencyFeatureId;
    private SqliteCommand _insertFeaturesCommand;
    private SqliteParameter _insertFeaturesPairId;
    private SqliteParameter _insertFeaturesName;
    private SqliteCommand _insertOptionalsCommand;
    private SqliteParameter _insertOptionalsDependencyFeatureId;
    private SqliteParameter _insertOptionalsFeature;

    public PackageDepedencyFeatureCommands(SqliteConnection connection)
    {
        _selectFeaturesCommand = connection.CreateCommand();
        _selectFeaturesCommand.CommandText = """
            SELECT DependencyFeatureID, DependencyFeatureName
            FROM PackageDependencyFeaturesV2
            WHERE PackageDependencyFeaturesV2.DependencyPairID = $pairId;
        """;

        _selectFeaturesPairId = _selectFeaturesCommand.CreateParameter();
        _selectFeaturesPairId.ParameterName = "pairId";
        _selectFeaturesCommand.Parameters.Add(_selectFeaturesPairId);

        _selectOptionalsCommand = connection.CreateCommand();
        _selectOptionalsCommand.CommandText = """
            SELECT PackageFeatures.FeatureName
            FROM PackageDependencyFeatureOptionalsV2, PackageFeatures
            WHERE PackageDependencyFeatureOptionalsV2.DependencyFeatureID = $dependencyFeature
            AND PackageDependencyFeatureOptionalsV2.PackageFeatureID = PackageFeatures.PackageFeatureID;
        """;

        _selectOptionalsDependencyFeatureId = _selectOptionalsCommand.CreateParameter();
        _selectOptionalsDependencyFeatureId.ParameterName = "dependencyFeature";
        _selectOptionalsCommand.Parameters.Add(_selectOptionalsDependencyFeatureId);

        _insertFeaturesCommand = connection.CreateCommand();
        _insertFeaturesCommand.CommandText = """
            INSERT INTO PackageDependencyFeaturesV2
            VALUES (NULL, $packagePairId, $featureName)
            RETURNING DependencyFeatureID;
        """;

        _insertFeaturesPairId = _insertFeaturesCommand.CreateParameter();
        _insertFeaturesPairId.ParameterName = "packagePairId";
        _insertFeaturesCommand.Parameters.Add(_insertFeaturesPairId);

        _insertFeaturesName = _insertFeaturesCommand.CreateParameter();
        _insertFeaturesName.ParameterName = "featureName";
        _insertFeaturesCommand.Parameters.Add(_insertFeaturesName);

        _insertOptionalsCommand = connection.CreateCommand();
        _insertOptionalsCommand.CommandText = """
            INSERT INTO PackageDependencyFeatureOptionalsV2
            SELECT NULL, $dependencyFeature, PackageFeatures.PackageFeatureID
            FROM PackageDependencyFeaturesV2, PackageDependenciesV2, PackageFeatures
            WHERE PackageDependencyFeaturesV2.DependencyFeatureID = $dependencyFeature
            AND PackageDependencyFeaturesV2.DependencyPairID = PackageDependenciesV2.DependencyPairID
            AND PackageDependenciesV2.PackageVersionID = PackageFeatures.PackageVersionID
            AND PackageFeatures.FeatureName = $featureName
            RETURNING FeatureOptionalID;
        """;

        _insertOptionalsDependencyFeatureId = _insertOptionalsCommand.CreateParameter();
        _insertOptionalsDependencyFeatureId.ParameterName = "dependencyFeature";
        _insertOptionalsCommand.Parameters.Add(_insertOptionalsDependencyFeatureId);

        _insertOptionalsFeature = _insertOptionalsCommand.CreateParameter();
        _insertOptionalsFeature.ParameterName = "featureName";
        _insertOptionalsCommand.Parameters.Add(_insertOptionalsFeature);
    }

    public void BeginTransaction(SqliteTransaction transaction)
    {
        _selectFeaturesCommand.Transaction = transaction;
        _selectOptionalsCommand.Transaction = transaction;
        _insertFeaturesCommand.Transaction = transaction;
        _insertOptionalsCommand.Transaction = transaction;
    }

    public void EndTransaction()
    {
        _selectFeaturesCommand.Transaction = null;
        _selectOptionalsCommand.Transaction = null;
        _insertFeaturesCommand.Transaction = null;
        _insertOptionalsCommand.Transaction = null;
    }

    public struct DependencyFeatures
    {
        public int id;
        public string feature;
        public List<string> sufficientFeatures;
    }

    public List<DependencyFeatures> GetDependencyFeatures(int dependencyPair)
    {
        _selectFeaturesPairId.Value = dependencyPair;

        SqliteDataReader reader;
        try
        {
            reader = _selectFeaturesCommand.ExecuteReader();
        }
        catch (Exception e)
        {
            Console.Error.WriteLine($"ERROR: PackageDepedencyFeatureCommands::GetDependencyFeatures: {e.Message}");
            return new();
        }

        List<DependencyFeatures> features = new();
        while (reader.Read())
        {
            int dependencyFeatureId = reader.GetInt32(0);
            string featureName = reader.GetString(1);

            _selectOptionalsDependencyFeatureId.Value = dependencyFeatureId;

            SqliteDataReader innerReader;
            try
            {
                innerReader = _selectOptionalsCommand.ExecuteReader();
            }
            catch (Exception e)
            {
                Console.Error.WriteLine($"ERROR: PackageDepedencyFeatureCommands::GetDependencyFeatures: {e.Message}");
                return new();
            }

            List<string> enablers = new();
            while (innerReader.Read())
            {
                string enabler = innerReader.GetString(0);
                enablers.Add(enabler);
            }

            DependencyFeatures dependencyFeatures = new();
            dependencyFeatures.id = dependencyFeatureId;
            dependencyFeatures.feature = featureName;
            dependencyFeatures.sufficientFeatures = enablers;
            features.Add(dependencyFeatures);

            innerReader.Close();
        }

        reader.Close();

        return features;
    }

    public void InsertDependencyFeatures(int dependencyPair, Dependency dependency)
    {
        _insertFeaturesPairId.Value = dependencyPair;

        SqliteDataReader reader;
        foreach (var (feature, enablers) in dependency.Features)
        {
            Console.WriteLine($"{dependency.Name} = {feature}");
            _insertFeaturesName.Value = feature;

            try
            {
                reader = _insertFeaturesCommand.ExecuteReader();
            }
            catch (Exception e)
            {
                Console.Error.WriteLine($"ERROR: PackageDepedencyFeatureCommands::InsertDependencyFeatures: {e.Message}");
                return;
            }

            reader.Read();
            int dependencyFeatureId = reader.GetInt32(0);
            reader.Close();

            _insertOptionalsDependencyFeatureId.Value = dependencyFeatureId;
            foreach (string enabler in enablers)
            {
                _insertOptionalsFeature.Value = enabler;

                try
                {
                    reader = _insertOptionalsCommand.ExecuteReader();
                }
                catch (Exception e)
                {
                    Console.Error.WriteLine($"ERROR: PackageDepedencyFeatureCommands::InsertDependencyFeatures: {e.Message}");
                    return;
                }

                reader.Close();
            }
        }
    }
}