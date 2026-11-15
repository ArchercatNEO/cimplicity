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
}