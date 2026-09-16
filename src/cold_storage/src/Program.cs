using System.Text;
using System.Text.Json;

if (args.Length == 0)
{
    Console.Error.WriteLine("ERROR: Missing filepath argument");
    return 0;
}

// TODO: find reliable way to regenerate database
string databasePath = args[0];
Database database = new Database(databasePath);
if (!File.Exists(databasePath))
{
    database.WriteDatabase();
}

var builder = WebApplication.CreateBuilder();
builder.Services.AddSingleton<Database>(database);

var app = builder.Build();
app.Urls.Add("http://localhost:8080");

app.MapGet("/packages", (Database db) =>
{
    string response = db.DumpPackages();
    return response;
});

// TODO: this feels insecure... (are URLs encypted?)
app.MapPost("/auth", (HttpContext context, Database db) =>
{
    var args = context.Request.Query;
    if (!args.TryGetValue("username", out var username))
    {
        Console.WriteLine("ERROR: missing username");
        return;
    }

    if (!args.TryGetValue("password", out var password))
    {
        Console.WriteLine("ERROR: missing password");
        return;
    }

    db.AddAuthor(username!, password!);
});

app.MapPost("/publish", async (HttpContext context, Database db) =>
{
    long size = context.Request.ContentLength.Value;
    byte[] buffer = new byte[size];
    await context.Request.Body.ReadAsync(buffer);
    string body = Encoding.ASCII.GetString(buffer);

    Dictionary<string, Dictionary<string, string>> packages = JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, string>>>(body);
    foreach (var (packageName, versions) in packages)
    {
        db.AddPackage("archercatneo", packageName, "awesome package", "http://your.house.com");
    }
});

app.Run();

database.Dispose();

return 0;