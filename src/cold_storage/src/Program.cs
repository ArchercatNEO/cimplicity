if (args.Length == 0)
{
    Console.Error.WriteLine("ERROR: Missing filepath argument");
    return 0;
}

string databasePath = args[0];
Database database = new Database(databasePath);
if (!File.Exists(databasePath))
{
    database.WriteDatabase();
}

var builder = WebApplication.CreateBuilder();
builder.Services.AddSingleton<Database>(database);

var app = builder.Build();
app.UseHttpsRedirection();
app.Urls.Add("http://localhost:8080");

app.MapGet("/packages", (Database db) =>
{
    string response = db.DumpPackages();
    return response;
});

app.Run();

database.Dispose();

return 0;