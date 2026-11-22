using System.Diagnostics;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Cimplicity.Types;

using ColdStorage;

string? databasePath = null;
bool rebuild = false;
for (int i = 0; i < args.Length; i++)
{
    if (args[i] == "--rebuild")
    {
        rebuild = true;
        continue;
    }

    databasePath = args[i];
}

if (databasePath == null)
{
    Console.Error.WriteLine("ERROR: Missing filepath argument");
    return 0;
}

if (rebuild)
{
    File.Delete(databasePath);
}

JsonSerializerOptions serializeOptions = new()
{
    Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    IncludeFields = true,
    WriteIndented = true,
};

// TODO: find reliable way to regenerate database
Database database = new Database(databasePath, serializeOptions);
if (rebuild)
{
    database.BeginTransaction();
    database.WriteDatabase();
    database.CommitTransaction();
}

var builder = WebApplication.CreateBuilder();
builder.Services.AddSingleton<Database>(database);

var app = builder.Build();

app.MapGet("/packages/c", (HttpContext context, Database db) =>
{
    Dictionary<string, Package>? packages = db.GetPackages();
    if (packages == null)
    {
        Console.Error.WriteLine("ERROR: Failed to query packages.");
        return Results.StatusCode(400);
    }

    string content = JsonSerializer.Serialize(packages, serializeOptions);
    return Results.Json(packages, serializeOptions, "application/json", 200);
});

app.MapPost("/auth", (HttpContext context, Database db) =>
{
    string? header = context.Request.Headers.Authorization;
    if (header == null)
    {
        Console.Error.WriteLine("ERROR: Missing HTTP authentication headers.");
        context.Response.StatusCode = 400;
        return;
    }

    string[] sections = header.Split(' ');
    if (sections[0] != "Basic")
    {
        Console.Error.WriteLine("ERROR: HTTP authentication only supports Basic.");
        context.Response.StatusCode = 400;
        return;
    }

    string base64 = sections[1];
    Console.WriteLine($"Decode {base64}");
    byte[] utf8 = Convert.FromBase64String(base64);
    string plaintext = Encoding.UTF8.GetString(utf8);

    int index = -1;
    for (int i = 0; i < plaintext.Length; i++)
    {
        if (plaintext[i] == ':')
        {
            index = i;
            break;
        }
    }

    if (index == -1)
    {
        Console.Error.WriteLine("ERROR: HTTP authentication header formatted wrong.");
        context.Response.StatusCode = 400;
        return;
    }


    string username = plaintext.Substring(0, index);
    string password = plaintext.Substring(index);

    string? sessionToken = database.Register(username, password);
    Debug.Assert(sessionToken != null);

    context.Response.StatusCode = 200;
    context.Response.Cookies.Append("SessionToken", sessionToken);
});

app.MapPost("/publish/package", async (HttpContext context, Database db) =>
{
    if (context.Request.ContentLength is null)
    {
        // Length Required
        return Results.StatusCode(411);
    }

    long size = context.Request.ContentLength.Value;
    byte[] buffer = new byte[size];
    await context.Request.Body.ReadExactlyAsync(buffer);
    string body = Encoding.ASCII.GetString(buffer);

    PackagePublish? package = JsonSerializer.Deserialize<PackagePublish>(body);
    if (package is null)
    {
        // Bad Request
        return Results.StatusCode(400);
    }

    // TODO: find from session token
    string author = "archercatneo";
    db.BeginTransaction();
    Error result = db.PackageInsert(author, package);
    if (result != Error.Ok)
    {
        // Not Found
        db.RollbackTransaction();
        return Results.StatusCode(404);
    }

    // Ok
    db.CommitTransaction();
    return Results.StatusCode(200);
});

app.MapPost("/publish/version", async (HttpContext context, Database db) =>
{
    if (context.Request.ContentLength is null)
    {
        // Length Required
        return Results.StatusCode(411);
    }

    long size = context.Request.ContentLength.Value;
    byte[] buffer = new byte[size];
    await context.Request.Body.ReadExactlyAsync(buffer);
    string body = Encoding.ASCII.GetString(buffer);

    PackageVersionPublish? package = JsonSerializer.Deserialize<PackageVersionPublish>(body);
    if (package is null)
    {
        // Bad Request
        return Results.StatusCode(400);
    }

    // TODO: validate session token
    db.BeginTransaction();
    Error result = db.PackageVersionInsert(package);
    if (result != Error.Ok)
    {
        // Not Found
        db.RollbackTransaction();
        return Results.StatusCode(404);
    }

    db.CommitTransaction();
    return Results.StatusCode(200);
});

app.Run("http://localhost:8080");

database.Dispose();

return 0;