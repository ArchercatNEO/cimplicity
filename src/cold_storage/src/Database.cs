using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace ColdStorage;

public class Database : IDisposable
{
    SqliteConnection connection;
    SqliteTransaction? transaction;
    JsonSerializerOptions serializeOptions;

    public Database(string databasePath, JsonSerializerOptions serializeOptions)
    {
        connection = new SqliteConnection($"Filename={databasePath}");
        connection.Open();

        this.serializeOptions = serializeOptions;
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

    public void BeginTransaction()
    {
        transaction = connection.BeginTransaction();
    }

    public void RollbackTransaction()
    {
        Debug.Assert(transaction != null);
        transaction.Rollback();
        transaction.Dispose();
        transaction = null;
    }

    public void CommitTransaction()
    {
        Debug.Assert(transaction != null);
        transaction.Commit();
        transaction.Dispose();
        transaction = null;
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

        using SqliteCommand createPackageFeatures = connection.CreateCommand();
        createPackageFeatures.CommandText = """
            CREATE TABLE PackageFeatures (
                PackageFeatureID integer PRIMARY KEY,
                PackageVersionID int,
                FeatureName varchar(32)
            );
        """;

        createPackageFeatures.ExecuteNonQuery();

        using SqliteCommand createPackageDependencies = connection.CreateCommand();
        createPackageDependencies.CommandText = """
            CREATE TABLE PackageDependencies (
                PackagePairID INTEGER PRIMARY KEY,
                PackageVersionID INT,
                DependencyVersionID INT
            );
        """;

        createPackageDependencies.ExecuteNonQuery();

        using SqliteCommand createPackageDependenciesOptional = connection.CreateCommand();
        createPackageDependenciesOptional.CommandText = """
            CREATE TABLE PackageDependencyOptionals (
                PackagePairID INT,
                FeatureID INT
            );
        """;

        createPackageDependenciesOptional.ExecuteNonQuery();

        using SqliteCommand createPackageDependencyFeatures = connection.CreateCommand();
        createPackageDependencyFeatures.CommandText = """
            CREATE TABLE PackageDependencyFeatures (
                PackagePairID INT,
                DependencyFeatureID INT,
                PackageFeatureID INT
            );
        """;

        createPackageDependencyFeatures.ExecuteNonQuery();
    }

    public string QueryPackages()
    {
        using SqliteCommand selectPackages = connection.CreateCommand();
        selectPackages.CommandText = """
            SELECT Url, PackageName, Version, Hash, PackageVersionID
            FROM Packages, PackageVersions
            WHERE Packages.PackageId = PackageVersions.PackageId
        """;

        Dictionary<string, Package> packages = new();
        using SqliteDataReader reader = selectPackages.ExecuteReader();
        while (reader.Read())
        {
            string packageUrl = reader.GetString(0);
            string packageName = reader.GetString(1);
            string packageVersion = reader.GetString(2);
            string packageHash = reader.GetString(3);
            int packageVersionId = reader.GetInt32(4);

            List<string> features = GetPackageFeatures(packageVersionId);

            using SqliteCommand selectPackageDependencies = connection.CreateCommand();
            selectPackageDependencies.CommandText = """
                SELECT PackagePairID, PackageName, Version
                FROM PackageDependencies, PackageVersions, Packages
                WHERE PackageDependencies.PackageVersionID = $packageVersion
                AND PackageVersions.PackageVersionID = DependencyVersionID
                AND Packages.PackageID = PackageVersions.PackageVersionID
            """;

            selectPackageDependencies.Parameters.AddWithValue("packageVersion", packageVersionId);

            List<Dependency> dependencies = new();
            using SqliteDataReader dependencyReader = selectPackageDependencies.ExecuteReader();
            while (dependencyReader.Read())
            {
                int pairId = dependencyReader.GetInt32(0);
                string dependencyName = dependencyReader.GetString(1);
                string dependencyVersion = dependencyReader.GetString(2);
                List<string> dependencyOptionals = GetDependencyOptionals(pairId);
                Dictionary<string, List<string>> dependencyFeatures = GetDependencyFeatures(pairId);

                Dependency dependency = new()
                {
                    Name = dependencyName,
                    Version = dependencyVersion,
                    Optionals = dependencyOptionals,
                    Features = dependencyFeatures
                };

                dependencies.Add(dependency);
            }

            PackageVersion version = new()
            {
                Hash = packageHash,
                Features = features,
                Dependencies = dependencies
            };

            Package? package = null;
            if (packages.TryGetValue(packageName, out package))
            {
                package.Versions.Add(packageVersion, version);
            }
            else
            {
                package = new()
                {
                    Src = packageUrl,
                    Versions = new Dictionary<string, PackageVersion>()
                };

                package.Versions.Add(packageVersion, version);
                packages.Add(packageName, package);
            }
        }

        return JsonSerializer.Serialize(packages, serializeOptions);
    }

    private List<string> GetPackageFeatures(int packageVersionId)
    {
        using SqliteCommand selectPackageFeatures = connection.CreateCommand();
        selectPackageFeatures.CommandText = """
            SELECT FeatureName
            FROM PackageFeatures
            WHERE PackageFeatures.PackageVersionID = $packageVersion
        """;

        selectPackageFeatures.Parameters.AddWithValue("packageVersion", packageVersionId);

        List<string> features = new();
        using SqliteDataReader featureReader = selectPackageFeatures.ExecuteReader();
        while (featureReader.Read())
        {
            string packageFeature = featureReader.GetString(0);
            features.Add(packageFeature);
        }

        return features;
    }

    private List<string> GetDependencyOptionals(int pairId)
    {
        using SqliteCommand selectDependencyOptionals = connection.CreateCommand();
        selectDependencyOptionals.CommandText = """
            SELECT FeatureName
            FROM PackageDependencyOptionals, PackageFeatures
            WHERE PackageDependencyOptionals.PackagePairID = $pairId
            AND PackageDependencyOptionals.FeatureID = PackageFeatures.PackageFeatureID
        """;

        selectDependencyOptionals.Parameters.AddWithValue("pairId", pairId);

        List<string> optionals = new();
        SqliteDataReader optionalsReader = selectDependencyOptionals.ExecuteReader();
        while (optionalsReader.Read())
        {
            string featureName = optionalsReader.GetString(0);
            optionals.Add(featureName);
        }

        return optionals;
    }

    private Dictionary<string, List<string>> GetDependencyFeatures(int pairId)
    {
        using SqliteCommand selectDependencyFeatures = connection.CreateCommand();
        selectDependencyFeatures.CommandText = """
            SELECT DependencyFeatureID, FeatureName
            FROM PackageDependencyFeatures, PackageFeatures
            WHERE PackageDependencyFeatures.PackagePairID = $pairId
            AND PackageFeatures.PackageFeatureID = PackageDependencyFeatures.DependencyFeatureID
        """;

        selectDependencyFeatures.Parameters.AddWithValue("pairId", pairId);

        Dictionary<string, List<string>> features = new();
        SqliteDataReader dependencyFeatureReader = selectDependencyFeatures.ExecuteReader();
        while (dependencyFeatureReader.Read())
        {
            int featureId = dependencyFeatureReader.GetInt32(0);
            string featureName = dependencyFeatureReader.GetString(1);

            if (features.ContainsKey(featureName))
            {
                continue;
            }
            else
            {
                using SqliteCommand selectOptionalFeatures = connection.CreateCommand();
                selectOptionalFeatures.CommandText = """
                    SELECT FeatureName
                    FROM PackageDependencyFeatures, PackageFeatures
                    WHERE PackageDependencyFeatures.PackagePairID = $pairId
                    AND PackageFeatures.PackageFeatureID = PackageDependencyFeatures.PackageFeatureID
                """;

                selectOptionalFeatures.Parameters.AddWithValue("pairId", pairId);

                List<string> optionals = new();
                SqliteDataReader optionalReader = selectOptionalFeatures.ExecuteReader();
                while (optionalReader.Read())
                {
                    string enablingFeature = optionalReader.GetString(0);

                    optionals.Add(enablingFeature);
                }

                features.Add(featureName, optionals);
            }
        }

        return features;
    }

    public void WriteDatabase()
    {
        CreateDatabaseV1();

        // Testing does not require a strong password.
        AuthorInsert("ArchercatNEO", "Password1234");
        AuthorInsert("OENtacrehcrA", "4321drowssaP");

        string[] packages = ["dav1d", "svt-av1", "libx264", "libx265"];
        foreach (string package in packages)
        {
            PackagePublish publish = new()
            {
                SessionToken = 67,
                Url = $"https://archercatneo.com/{package}",
                Description = "Your Mum",
                Name = package,
                Version = "1.0.0",
                Hash = "sha256-hguhugasgaiusgdausd",
                Features = ["predictive"],
                Dependencies = new()
            };

            PackageInsert("ArchercatNEO", publish);
        }

        List<Dependency> ffmpegDeps = new();
        foreach (string package in packages)
        {
            Dependency dep = new()
            {
                Name = package,
                Version = "1.0.0",
                Optionals = [package],
                Features = new()
                {
                    {"predictive", ["predictive"] }
                }
            };

            ffmpegDeps.Add(dep);
        }

        PackagePublish ffmpreg = new()
        {
            SessionToken = 67,
            Url = $"https://archercatneo.com/ffmpreg",
            Description = "The best video encoder/decoder",
            Name = "ffmpreg",
            Version = "1.0.0",
            Hash = "sha256-hguhugasgaiusgdausd",
            Features = [.. packages, "predictive"],
            Dependencies = ffmpegDeps
        };

        try
        {
            PackageInsert("ArchercatNEO", ffmpreg);
        }
        catch (Exception e)
        {
            Console.Error.WriteLine(e.Message);
            Console.Error.WriteLine(e.StackTrace);
        }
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

    public void AuthorInsert(string username, string password)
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

    public Error PackageInsert(string username, PackagePublish package)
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
            Console.Error.WriteLine("ERROR: no such author.");
            return Error.NoSuchUser;
        }

        int userId = reader.GetInt32(0);

        using SqliteCommand insertQuery = connection.CreateCommand();
        insertQuery.CommandText = """
            INSERT INTO Packages
            VALUES(NULL, $userId, $packageName, $packageDescription, $url);
        """;

        insertQuery.Parameters.AddWithValue("userId", userId);
        insertQuery.Parameters.AddWithValue("packageName", package.Name);
        insertQuery.Parameters.AddWithValue("packageDescription", package.Description);
        insertQuery.Parameters.AddWithValue("url", package.Url);

        insertQuery.ExecuteNonQuery();

        Error result = PackageVersionInsert(package);
        return result;
    }

    public Error PackageVersionInsert(PackageVersionPublish package)
    {
        // TODO: can this be combined into a single query?
        using SqliteCommand packageidQuery = connection.CreateCommand();
        packageidQuery.CommandText = """
            SELECT PackageID
            FROM Packages
            WHERE PackageName = $name
        """;

        packageidQuery.Parameters.AddWithValue("name", package.Name);

        SqliteDataReader reader = packageidQuery.ExecuteReader();
        if (!reader.Read())
        {
            Console.Error.WriteLine("ERROR: no such package.");
            return Error.NoSuchPackage;
        }

        int packageId = reader.GetInt32(0);

        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO PackageVersions
            VALUES(NULL, $packageId, $packageVersion, $hash);
        """;

        command.Parameters.AddWithValue("packageId", packageId);
        command.Parameters.AddWithValue("packageVersion", package.Version);
        command.Parameters.AddWithValue("hash", package.Hash);

        command.ExecuteNonQuery();

        using SqliteCommand packageVersionIdQuery = connection.CreateCommand();
        packageVersionIdQuery.CommandText = """
            SELECT PackageVersionID
            FROM PackageVersions
            WHERE PackageID = $packageId
            AND Version = $version
        """;

        packageVersionIdQuery.Parameters.AddWithValue("packageId", packageId);
        packageVersionIdQuery.Parameters.AddWithValue("version", package.Version);

        SqliteDataReader packageVersionReader = packageVersionIdQuery.ExecuteReader();
        if (!packageVersionReader.Read())
        {
            Console.Error.WriteLine("ERROR: no such package.");
            return Error.NoSuchPackageVersion;
        }

        int packageVersionId = packageVersionReader.GetInt32(0);

        Error result = PackageFeaturesInsert(packageVersionId, package.Features);
        if (result != Error.Ok)
        {
            return result;
        }

        result = PackageDependenciesInsert(packageVersionId, package.Dependencies);
        return result;
    }

    private Error PackageFeaturesInsert(int packageId, List<string> features)
    {
        SqliteCommand insertFeature = connection.CreateCommand();
        insertFeature.CommandText = """
            INSERT INTO PackageFeatures
            VALUES (NULL, $packageId, $name)
        """;

        insertFeature.Parameters.AddWithValue("packageId", packageId);

        SqliteParameter featureName = insertFeature.CreateParameter();
        featureName.ParameterName = "name";
        insertFeature.Parameters.Add(featureName);

        foreach (string feature in features)
        {
            featureName.Value = feature;
            insertFeature.ExecuteNonQuery();
        }

        return Error.Ok;
    }

    private Error PackageDependenciesInsert(int packageId, List<Dependency> dependencies)
    {
        SqliteCommand insertPackageDependencies = connection.CreateCommand();
        insertPackageDependencies.CommandText = """
            INSERT INTO PackageDependencies
            VALUES (NULL, $packageId, $dependencyId)
        """;

        insertPackageDependencies.Parameters.AddWithValue("packageId", packageId);

        SqliteParameter dependencyIdParamater = insertPackageDependencies.CreateParameter();
        dependencyIdParamater.ParameterName = "dependencyId";
        insertPackageDependencies.Parameters.Add(dependencyIdParamater);

        foreach (Dependency dependency in dependencies)
        {
            SqliteCommand selectPackageId = connection.CreateCommand();
            selectPackageId.CommandText = """
                SELECT PackageVersionID
                FROM Packages, PackageVersions
                WHERE Packages.PackageName = $packageName
                AND Packages.PackageID = PackageVersions.PackageID
                AND PackageVersions.Version = $packageVersion
            """;

            selectPackageId.Parameters.AddWithValue("packageName", dependency.Name);
            selectPackageId.Parameters.AddWithValue("packageVersion", dependency.Version);

            SqliteDataReader packageIdReader = selectPackageId.ExecuteReader();
            if (!packageIdReader.Read())
            {
                Console.Error.WriteLine("ERROR: Failed to get dependency.");
                return Error.NoSuchDependency;
            }

            int dependencyId = packageIdReader.GetInt32(0);
            dependencyIdParamater.Value = dependencyId;
            insertPackageDependencies.ExecuteNonQuery();

            SqliteCommand selectPairId = connection.CreateCommand();
            selectPairId.CommandText = """
                SELECT PackagePairID
                FROM PackageDependencies
                WHERE PackageVersionID = $packageId
                AND DependencyVersionID = $dependencyId
            """;

            selectPairId.Parameters.AddWithValue("packageId", packageId);
            selectPairId.Parameters.AddWithValue("dependencyId", dependencyId);

            SqliteDataReader pairIdReader = selectPairId.ExecuteReader();
            if (!pairIdReader.Read())
            {
                Console.Error.WriteLine("ERROR: Package does not have such dependency.");
                return Error.MissingDependency;
            }
            
            int pairId = packageIdReader.GetInt32(0);

            foreach (string feature in dependency.Optionals)
            {
                SqliteCommand selectFeatureId = connection.CreateCommand();
                selectFeatureId.CommandText = """
                    SELECT PackageFeatureID
                    FROM PackageFeatures
                    WHERE PackageFeatures.PackageVersionID = $packageId
                    AND PackageFeatures.FeatureName = $featureName
                """;

                selectFeatureId.Parameters.AddWithValue("packageId", packageId);
                selectFeatureId.Parameters.AddWithValue("featureName", feature);

                SqliteDataReader featureIdReader = selectFeatureId.ExecuteReader();
                if (!featureIdReader.Read())
                {
                    Console.Error.WriteLine("ERROR: No such feature");
                    return Error.NoSuchFeature;
                }

                int featureId = featureIdReader.GetInt32(0);

                SqliteCommand insertPackageOptionals = connection.CreateCommand();
                insertPackageOptionals.CommandText = """
                    INSERT INTO PackageDependencyOptionals
                    VALUES ($pairId, $featureId)
                """;

                insertPackageOptionals.Parameters.AddWithValue("pairId", pairId);
                insertPackageOptionals.Parameters.AddWithValue("featureId", featureId);

                insertPackageOptionals.ExecuteNonQuery();
            }

            foreach (var (optionalFeature, enablingFeatures) in dependency.Features)
            {
                SqliteCommand selectDependencyFeatureId = connection.CreateCommand();
                selectDependencyFeatureId.CommandText = """
                    SELECT PackageFeatureID
                    FROM PackageFeatures
                    WHERE PackageFeatures.PackageVersionID = $packageId
                    AND PackageFeatures.FeatureName = $featureName
                """;

                selectDependencyFeatureId.Parameters.AddWithValue("packageId", dependencyId);
                selectDependencyFeatureId.Parameters.AddWithValue("featureName", optionalFeature);

                SqliteDataReader dependencyFeatureIdReader = selectDependencyFeatureId.ExecuteReader();
                if (!dependencyFeatureIdReader.Read())
                {
                    Console.Error.WriteLine("ERROR: No such feature");
                    return Error.NoSuchFeature;
                }

                int dependencyFeatureId = dependencyFeatureIdReader.GetInt32(0);

                if (enablingFeatures.Count == 0)
                {
                    SqliteCommand insertDependencyFeatureSingle = connection.CreateCommand();
                    insertDependencyFeatureSingle.CommandText = """
                        INSERT INTO PackageDependencyFeatures
                        VALUES ($pairId, $featureId, NULL)
                    """;

                    insertDependencyFeatureSingle.Parameters.AddWithValue("pairId", pairId);
                    insertDependencyFeatureSingle.Parameters.AddWithValue("featureId", dependencyFeatureId);

                    insertDependencyFeatureSingle.ExecuteNonQuery();
                }
                else
                {
                    // I'm a never nester
                    foreach (string enablingFeature in enablingFeatures)
                    {
                        SqliteCommand selectPackageFeatureId = connection.CreateCommand();
                        selectPackageFeatureId.CommandText = """
                            SELECT PackageFeatureID
                            FROM PackageFeatures
                            WHERE PackageFeatures.PackageVersionID = $packageId
                            AND PackageFeatures.FeatureName = $featureName
                        """;

                        selectPackageFeatureId.Parameters.AddWithValue("packageId", packageId);
                        selectPackageFeatureId.Parameters.AddWithValue("featureName", enablingFeature);

                        SqliteDataReader packageFeatureIdReader = selectPackageFeatureId.ExecuteReader();
                        if (!packageFeatureIdReader.Read())
                        {
                            Console.Error.WriteLine("ERROR: No such feature");
                            return Error.NoSuchFeature;
                        }

                        int packageFeatureId = packageFeatureIdReader.GetInt32(0);

                        SqliteCommand insertDependencyFeatureOptional = connection.CreateCommand();
                        insertDependencyFeatureOptional.CommandText = """
                            INSERT INTO PackageDependencyFeatures
                            VALUES ($pairId, $featureId, $packageFeatureId)
                        """;

                        insertDependencyFeatureOptional.Parameters.AddWithValue("pairId", pairId);
                        insertDependencyFeatureOptional.Parameters.AddWithValue("featureId", dependencyFeatureId);
                        insertDependencyFeatureOptional.Parameters.AddWithValue("packageFeatureId", packageFeatureId);

                        insertDependencyFeatureOptional.ExecuteNonQuery();
                    }
                }
            }
        }

        return Error.Ok;
    }
}
