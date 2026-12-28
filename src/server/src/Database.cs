using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using Cimplicity.Types;
using Microsoft.Data.Sqlite;

namespace Cimplicity.Server;

public struct Session
{
    public int userId;
    public string username;
    public DateTime lastAccess;
}

public class Database : IDisposable, IRepository
{
    private SqliteConnection _connection;
    private SqliteTransaction? _transaction;
    private Dictionary<string, Session> _activeSessions;
    private AuthorCommands _authors;
    private PackageCommands _packages;
    private PackageVersionCommands _packageVersions;
    private PackageFeatureCommands _packageFeatures;
    private PackageDepedencyCommands _packageDependencies;
    private PackageOptionalsCommands _packageOptionals;
    private PackageDepedencyFeatureCommands _packageDependencyFeatures;
    private JsonSerializerOptions _serializeOptions;

    public Database(string databasePath, JsonSerializerOptions serializeOptions)
    {
        _connection = new SqliteConnection($"Filename={databasePath}");
        _connection.Open();

        _transaction = null;

        _activeSessions = new();

        _authors = new AuthorCommands(_connection);
        _packages = new PackageCommands(_connection);
        _packageVersions = new PackageVersionCommands(_connection);
        _packageFeatures = new PackageFeatureCommands(_connection);
        _packageDependencies = new PackageDepedencyCommands(_connection);
        _packageOptionals = new PackageOptionalsCommands(_connection);
        _packageDependencyFeatures = new PackageDepedencyFeatureCommands(_connection);

        _serializeOptions = serializeOptions;
    }

    ~Database()
    {
        _connection.Close();
        _connection.Dispose();
    }

    public void Dispose()
    {
        _connection.Close();
        _connection.Dispose();
        GC.SuppressFinalize(this);
    }

    public void BeginTransaction()
    {
        _transaction = _connection.BeginTransaction();
        _authors.BeginTransaction(_transaction);
        _packages.BeginTransaction(_transaction);
        _packageVersions.BeginTransaction(_transaction);
        _packageFeatures.BeginTransaction(_transaction);
        _packageDependencies.BeginTransaction(_transaction);
        _packageOptionals.BeginTransaction(_transaction);
        _packageDependencyFeatures.BeginTransaction(_transaction);
    }

    public void RollbackTransaction()
    {
        Debug.Assert(_transaction != null);
        _authors.EndTransaction();
        _packages.EndTransaction();
        _packageVersions.EndTransaction();
        _packageFeatures.EndTransaction();
        _packageDependencies.EndTransaction();
        _packageOptionals.EndTransaction();
        _packageDependencyFeatures.EndTransaction();
        _transaction.Rollback();
        _transaction.Dispose();
        _transaction = null;
    }

    public void CommitTransaction()
    {
        Debug.Assert(_transaction != null);
        _authors.EndTransaction();
        _packages.EndTransaction();
        _packageVersions.EndTransaction();
        _packageFeatures.EndTransaction();
        _packageDependencies.EndTransaction();
        _packageOptionals.EndTransaction();
        _packageDependencyFeatures.EndTransaction();
        _transaction.Commit();
        _transaction.Dispose();
        _transaction = null;
    }

    public Dictionary<string, Package>? GetPackages()
    {
        List<PackageCommands.Package>? internalPackages = _packages.GetPackages();
        if (internalPackages == null)
        {
            return null;
        }

        Dictionary<string, Package> packages = new();
        foreach (PackageCommands.Package internalPackage in internalPackages)
        {
            var internalVersions = _packageVersions.GetVersions(internalPackage.id);
            if (internalVersions == null)
            {
                continue;
            }

            Dictionary<string, PackageVersion> versions = new();
            foreach (var internalVersion in internalVersions)
            {
                var internalFeatures = _packageFeatures.GetFeatures(internalVersion.id);
                if (internalFeatures == null)
                {
                    continue;
                }

                var features = internalFeatures.Select(feature => feature.name).ToList();

                var internalDependenices = _packageDependencies.GetDependencies(internalVersion.id);
                if (internalDependenices == null)
                {
                    continue;
                }

                var dependencies = internalDependenices.Select(dependency =>
                {
                    var internalOptionals = _packageOptionals.GetOptionals(dependency.pairId) ?? new();
                    var optionals = internalOptionals.Select(optional => optional.feature).ToList();

                    var internalDependencyFeatures = _packageDependencyFeatures.GetDependencyFeatures(dependency.pairId);
                    Dictionary<string, List<string>> dependencyFeatures = new();
                    dependencyFeatures = internalDependencyFeatures.Aggregate(dependencyFeatures, (accum, dependencyFeature) =>
                    {
                        accum.Add(dependencyFeature.feature, dependencyFeature.sufficientFeatures);
                        return accum;
                    });


                    return new Dependency()
                    {
                        Name = dependency.name,
                        Version = dependency.version,
                        Optionals = optionals,
                        Features = dependencyFeatures,
                    };
                }).ToList();

                PackageVersion version = new()
                {
                    Hash = internalVersion.hash,
                    Features = features,
                    Dependencies = dependencies
                };

                versions.Add(internalVersion.version, version);
            }

            Package package = new()
            {
                Src = internalPackage.url,
                Versions = versions
            };

            packages.Add(internalPackage.name, package);
        }

        return packages;
    }

    public string Register(string username, string password)
    {
        AuthorCommands.User? user = _authors.GetUser(username);
        if (user != null)
        {
            throw new ColdStorageException(HttpStatusCode.BadRequest, "User already exists.");
        }

        int userId = _authors.Insert(username, password);

        byte[] noise = new byte[16];
        Random.Shared.NextBytes(noise);
        byte[] hashedNoise = SHA256.HashData(noise);
        string sessionToken = Convert.ToBase64String(hashedNoise);

        Session newSession = new Session()
        {
            userId = userId,
            username = username,
            lastAccess = DateTime.UtcNow
        };

        _activeSessions.Add(sessionToken, newSession);

        return sessionToken;
    }

    public string Login(string username, string password)
    {
        AuthorCommands.User? maybeUser = _authors.GetUser(username);
        if (maybeUser == null)
        {
            throw new ColdStorageException(HttpStatusCode.NotFound, "User does not exist.");
        }

        AuthorCommands.User user = maybeUser.Value;
        bool passwordMatch = _authors.CompareHash(password, user.passwordHash, user.passwordSalt);
        if (!passwordMatch)
        {
            // TODO: better HTTP error code?
            throw new ColdStorageException(HttpStatusCode.BadRequest, "Incorrect password.");
        }

        string? maybeSessionToken = null;
        foreach (var (sessionToken, session) in _activeSessions)
        {
            if (session.userId == user.userId)
            {
                maybeSessionToken = sessionToken;
                break;
            }
        }

        if (maybeSessionToken != null)
        {
            Session activeSession = _activeSessions[maybeSessionToken];
            activeSession.lastAccess = DateTime.UtcNow;
            _activeSessions[maybeSessionToken] = activeSession;

            return maybeSessionToken;
        }

        byte[] noise = new byte[16];
        Random.Shared.NextBytes(noise);
        byte[] hashedNoise = SHA256.HashData(noise);
        string newSessionToken = Convert.ToBase64String(hashedNoise);

        Session newSession = new Session()
        {
            userId = user.userId,
            username = username,
            lastAccess = DateTime.UtcNow
        };

        _activeSessions.Add(newSessionToken, newSession);

        return newSessionToken;
    }

    public void PublishPackage(string token, PackagePublish package)
    {
        bool loggedIn = _activeSessions.TryGetValue(token, out Session session);
        if (!loggedIn)
        {
            // TODO: fail
            return;
        }

        DateTime timeout = session.lastAccess.AddMinutes(15);
        if (session.lastAccess.CompareTo(timeout) >= 0)
        {
            // TODO: connection timed out.
            return;
        }

        session.lastAccess = DateTime.UtcNow;
        _activeSessions[token] = session;

        bool exists = _packages.TryGetPackage(package.Name, out PackageCommands.Package dbPackage);
        if (exists)
        {
            // TODO: already exists
            return;
        }

        _packages.Insert(session.userId, package);
        PublishPackageVersion(token, package);
    }

    public void PublishPackageVersion(string token, PackageVersionPublish package)
    {
        bool loggedIn = _activeSessions.TryGetValue(token, out Session session);
        if (!loggedIn)
        {
            // TODO: fail
            return;
        }

        DateTime timeout = session.lastAccess.AddMinutes(15);
        if (session.lastAccess.CompareTo(timeout) >= 0)
        {
            // TODO: connection timed out.
            return;
        }

        session.lastAccess = DateTime.UtcNow;
        _activeSessions[token] = session;

        bool exists = _packages.TryGetPackage(package.Name, out PackageCommands.Package dbPackage);
        if (!exists)
        {
            // TODO: package doesn't exist
            return;
        }

        if (session.userId != dbPackage.userId)
        {
            // TODO: user doesn't match
            return;
        }

        _packageVersions.InsertPackage(dbPackage.id, package);
        _packageFeatures.InsertFeatures(dbPackage.id, package);

        List<int> pairIds = _packageDependencies.InsertDependencies(dbPackage.id, package);
        Debug.Assert(pairIds.Count == package.Dependencies.Count, "Dependency count doesn't match");
        for (int i = 0; i < pairIds.Count; i++)
        {
            int pairId = pairIds[i];
            Dependency dependency = package.Dependencies[i];

            _packageOptionals.InsertOptionals(pairId, dependency);
            _packageDependencyFeatures.InsertDependencyFeatures(pairId, dependency);
        }
    }

    public void CreateDatabaseV1()
    {
        using SqliteCommand createDatabase = _connection.CreateCommand();
        createDatabase.CommandText = """
            CREATE TABLE Authors (
                UserID integer PRIMARY KEY,
                Username varchar(64),
                PasswordHash char(44),
                PasswordSalt char(44)
            );

            CREATE TABLE Packages (
                PackageID integer PRIMARY KEY,
                UserID int,
                PackageName varchar(64),
                PackageDescription text,
                Url varchar(256)
            );

            CREATE TABLE PackageVersions (
                PackageVersionID integer PRIMARY KEY,
                PackageID int,
                Version varchar(32),
                Hash char(44)
            );

            CREATE TABLE PackageFeatures (
                PackageFeatureID integer PRIMARY KEY,
                PackageVersionID int,
                FeatureName varchar(32)
            );

            CREATE TABLE PackageDependenciesV2 (
                DependencyPairID INTEGER PRIMARY KEY,
                PackageVersionID INT,
                DependencyID INT,
                DependencyVersions VARCHAR(16)
            );

            CREATE TABLE PackageDependencyOptionalsV2 (
                DependencyOptionalID INTEGER PRIMARY KEY,
                DependencyPairID INT,
                PackageFeatureID INT
            );

            CREATE TABLE PackageDependencyFeaturesV2 (
                DependencyFeatureID INTEGER PRIMARY KEY,
                DependencyPairID INT,
                DependencyFeatureName VARCHAR(32)
            );

            CREATE TABLE PackageDependencyFeatureOptionalsV2 (
                FeatureOptionalID INTEGER PRIMARY KEY,
                DependencyFeatureID INT,
                PackageFeatureID INT
            );

            CREATE TABLE PackageDependencies (
                PackagePairID INTEGER PRIMARY KEY,
                PackageVersionID INT,
                DependencyVersionID INT
            );

            CREATE TABLE PackageDependencyOptionals (
                PackagePairID INT,
                FeatureID INT
            );

            CREATE TABLE PackageDependencyFeatures (
                PackagePairID INT,
                DependencyFeatureID INT,
                PackageFeatureID INT
            );
        """;

        createDatabase.ExecuteNonQuery();
    }

    public string QueryPackages()
    {
        using SqliteCommand selectPackages = _connection.CreateCommand();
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

            using SqliteCommand selectPackageDependencies = _connection.CreateCommand();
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

        return JsonSerializer.Serialize(packages, _serializeOptions);
    }

    private List<string> GetPackageFeatures(int packageVersionId)
    {
        using SqliteCommand selectPackageFeatures = _connection.CreateCommand();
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
        using SqliteCommand selectDependencyOptionals = _connection.CreateCommand();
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
        using SqliteCommand selectDependencyFeatures = _connection.CreateCommand();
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
                using SqliteCommand selectOptionalFeatures = _connection.CreateCommand();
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
        _authors.Insert("ArchercatNEO", "Password1234");
        _authors.Insert("OENtacrehcrA", "4321drowssaP");

        string[] packages = ["dav1d", "svt-av1", "libx264", "libx265"];
        foreach (string package in packages)
        {
            PackagePublish publish = new()
            {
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

    public Error PackageInsert(string username, PackagePublish package)
    {
        // TODO: can this be combined into a single query?
        using SqliteCommand useridQuery = _connection.CreateCommand();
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

        using SqliteCommand insertQuery = _connection.CreateCommand();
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
        using SqliteCommand packageidQuery = _connection.CreateCommand();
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

        using SqliteCommand command = _connection.CreateCommand();
        command.CommandText = """
            INSERT INTO PackageVersions
            VALUES(NULL, $packageId, $packageVersion, $hash);
        """;

        command.Parameters.AddWithValue("packageId", packageId);
        command.Parameters.AddWithValue("packageVersion", package.Version);
        command.Parameters.AddWithValue("hash", package.Hash);

        command.ExecuteNonQuery();

        using SqliteCommand packageVersionIdQuery = _connection.CreateCommand();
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
        SqliteCommand insertFeature = _connection.CreateCommand();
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
        SqliteCommand insertPackageDependencies = _connection.CreateCommand();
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
            SqliteCommand selectPackageId = _connection.CreateCommand();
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

            SqliteCommand selectPairId = _connection.CreateCommand();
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
                SqliteCommand selectFeatureId = _connection.CreateCommand();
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

                SqliteCommand insertPackageOptionals = _connection.CreateCommand();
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
                SqliteCommand selectDependencyFeatureId = _connection.CreateCommand();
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
                    SqliteCommand insertDependencyFeatureSingle = _connection.CreateCommand();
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
                        SqliteCommand selectPackageFeatureId = _connection.CreateCommand();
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

                        SqliteCommand insertDependencyFeatureOptional = _connection.CreateCommand();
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
