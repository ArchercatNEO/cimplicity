using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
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
                    Revision = internalVersion.revision,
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

    public void PublishV1(string token, PackageMetadata metadata)
    {
        bool loggedIn = _activeSessions.TryGetValue(token, out Session session);
        if (!loggedIn)
        {
            throw new ColdStorageException(HttpStatusCode.Unauthorized, "Must be logged in to publish.");
        }

        DateTime timeout = session.lastAccess.AddMinutes(15);
        if (session.lastAccess.CompareTo(timeout) >= 0)
        {
            throw new ColdStorageException(HttpStatusCode.RequestTimeout, "Logged out after idle period.");
        }

        session.lastAccess = DateTime.UtcNow;
        _activeSessions[token] = session;

        ValidatePackage(metadata);

        int packageId;
        bool exists = _packages.TryGetPackage(metadata.Name, out PackageCommands.Package dbPackage);
        if (exists)
        {
            if (session.userId != dbPackage.userId)
            {
                throw new ColdStorageException(HttpStatusCode.Forbidden, "You must own the package to publish a version.");
            }
            
            List<PackageVersionCommands.PackageVersion>? versions = _packageVersions.GetVersions(dbPackage.id);
            Debug.Assert(versions != null);
            foreach (var version in versions)
            {
                if (version.version == metadata.Version)
                {
                    throw new ColdStorageException(HttpStatusCode.BadRequest, "Package version already exists.");
                }
            }

            PackageCommands.Package newMetadata = new()
            {
                id = dbPackage.id,
                description = metadata.Summary,
                url = metadata.Repository
            };

            _packages.UpdatePackage(newMetadata);

            packageId = dbPackage.id;
        }
        else
        {
            packageId = _packages.Insert(session.userId, metadata);
        }

        _packageVersions.InsertPackage(packageId, metadata);
        _packageFeatures.InsertFeatures(packageId, metadata);

        List<int> pairIds = _packageDependencies.InsertDependencies(packageId, metadata);
        Debug.Assert(pairIds.Count == metadata.Dependencies.Count, "Dependency count doesn't match");
        for (int i = 0; i < pairIds.Count; i++)
        {
            int pairId = pairIds[i];
            Dependency dependency = metadata.Dependencies[i];

            _packageOptionals.InsertOptionals(pairId, dependency);
            _packageDependencyFeatures.InsertDependencyFeatures(pairId, dependency);
        }
    }

    private void ValidatePackage(PackageMetadata metadata)
    {
        // Validate the URL points to a well-known git repository.
        string pattern = "https://(github\\.com)|(gitlab\\.com)|(codeberg\\.org)/.*";
        bool validGit = Regex.IsMatch(metadata.Repository, pattern);
        if (!validGit)
        {
            throw new ColdStorageException(HttpStatusCode.BadRequest, "Repository URL is not allowed.");
        }
    }

    public void CreateDatabaseV1()
    {
        using SqliteCommand createDatabase = _connection.CreateCommand();
        createDatabase.CommandText = """
            CREATE TABLE Authors (
                UserID INTEGER PRIMARY KEY,
                Username VARCHAR(64),
                PasswordHash CHAR(44),
                PasswordSalt CHAR(44)
            );

            CREATE TABLE Packages (
                PackageID INTEGER PRIMARY KEY,
                UserID INT,
                PackageName VARCHAR(64),
                PackageDescription TEXT,
                Url VARCHAR(256)
            );

            CREATE TABLE PackageVersions (
                PackageVersionID INTEGER PRIMARY KEY,
                PackageID INT,
                Version VARCHAR(32),
                Revision VARCHAR(32),
                Hash CHAR(44)
            );

            CREATE TABLE PackageFeatures (
                PackageFeatureID INTEGER PRIMARY KEY,
                PackageVersionID INT,
                FeatureName VARCHAR(32)
            );

            CREATE TABLE PackageDependenciesV2 (
                DependencyPairID INTEGER PRIMARY KEY,
                PackageVersionID INT,
                DependencyID INT,
                DependencyVersions VARCHAR(16),
            );

            CREATE TABLE PackageDependencyOptionalsV2 (
                DependencyOptionalID INTEGER PRIMARY KEY,
                DependencyPairID INT,
                PackageFeatureID INT,
            );

            CREATE TABLE PackageDependencyFeaturesV2 (
                DependencyFeatureID INTEGER PRIMARY KEY,
                DependencyPairID INT,
                DependencyFeatureName VARCHAR(32),
            );

            CREATE TABLE PackageDependencyFeatureOptionalsV2 (
                FeatureOptionalID INTEGER PRIMARY KEY,
                DependencyFeatureID INT,
                PackageFeatureID INT,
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
}
