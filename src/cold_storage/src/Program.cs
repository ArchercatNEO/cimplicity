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

app.MapGet("/packages/c", (Database db) =>
{
    string response = db.QueryPackages();
    return Results.Content(response, "application/json", Encoding.UTF8, 200);
});

// TODO: this feels insecure... (are URLs encypted?)
app.MapPost("/auth", (HttpContext context, Database db) =>
{
    var args = context.Request.Query;
    if (!args.TryGetValue("username", out var username))
    {
        Console.Error.WriteLine("ERROR: missing username");
        return Results.StatusCode(400);
    }

    if (!args.TryGetValue("password", out var password))
    {
        Console.Error.WriteLine("ERROR: missing password");
        return Results.StatusCode(400);
    }

    Error err = db.Authors.Insert(username!, password!);

    return Results.StatusCode(200);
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