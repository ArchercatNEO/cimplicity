using System.Diagnostics;
using System.Net;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Cimplicity.Types;

using Cimplicity.Server;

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

JsonSerializerOptions deserializeOptions = new()
{
    IncludeFields = true,
};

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
    database.CreateDatabaseV1();
    database.CommitTransaction();
}

var builder = WebApplication.CreateBuilder();
builder.Services.AddSingleton<Database>(database);

var app = builder.Build();

app.MapGet("/packages/c", async (HttpContext context, Database db) =>
{
    Dictionary<string, Package> packages;
    try
    {
        packages = db.GetPackages();
    }
    catch (ColdStorageException e)
    {
        context.Response.StatusCode = (int)e.ErrorCode;
        context.Response.ContentType = "text/plain";
        await context.Response.WriteAsync(e.ErrorDescription);
        return;
    }

    context.Response.StatusCode = (int)HttpStatusCode.OK;
    context.Response.ContentType = "application/json";
    await context.Response.WriteAsJsonAsync(packages, serializeOptions);
});

app.MapPost("/auth/register", async (HttpContext context, Database db) =>
{
    string sessionToken;
    try
    {
        var (username, password) = Utils.ExtractHeader(context.Request.Headers.Authorization);
        sessionToken = database.Register(username, password);
    }
    catch (ColdStorageException e)
    {
        context.Response.StatusCode = (int)e.ErrorCode;
        context.Response.ContentType = "text/plain";
        await context.Response.WriteAsync(e.ErrorDescription);
        return;
    }

    context.Response.StatusCode = (int)HttpStatusCode.OK;
    context.Response.Cookies.Append("SessionToken", sessionToken);
});

app.MapPost("/auth/login", async (HttpContext context, Database db) =>
{
    string sessionToken;
    try
    {
        var (username, password) = Utils.ExtractHeader(context.Request.Headers.Authorization);
        sessionToken = database.Login(username, password);
    }
    catch (ColdStorageException e)
    {
        context.Response.StatusCode = (int)e.ErrorCode;
        context.Response.ContentType = "text/plain";
        await context.Response.WriteAsync(e.ErrorDescription);
        return;
    }

    context.Response.StatusCode = (int)HttpStatusCode.OK;
    context.Response.Cookies.Append("SessionToken", sessionToken);
});

app.MapPost("/publish/package", async (HttpContext context, Database db) =>
{
    bool loggedIn = context.Request.Cookies.TryGetValue("SessionToken", out string? token);
    if (token == null)
    {
        context.Response.StatusCode = 400;
        return;
    }

    PackagePublish? package = await JsonSerializer.DeserializeAsync<PackagePublish>(context.Request.Body, deserializeOptions);
    if (package is null)
    {
        // Bad Request
        context.Response.StatusCode = 400;
        return;
    }

    db.BeginTransaction();

    try
    {
        db.PublishPackage(token, package);
    }
    catch (Exception e)
    {
        Console.Error.WriteLine($"ERROR: Rolling back: {e.Message}");
        db.RollbackTransaction();
        context.Response.StatusCode = 400;
        return;
    }

    // Ok
    db.CommitTransaction();
    context.Response.StatusCode = 200;
    return;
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