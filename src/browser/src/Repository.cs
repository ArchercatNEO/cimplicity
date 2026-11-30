using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Cimplicity.Types;

namespace Cimplicity.Browser;

public class Repository : IRepository
{
    private CookieContainer _cookies;
    private HttpClient _client;

    public Repository()
    {
        _cookies = new CookieContainer();

        var httpHandler = new HttpClientHandler()
        {
            CookieContainer = _cookies
        };

        _client = new HttpClient(httpHandler);
        _client.BaseAddress = new Uri("http://localhost:8080/");
    }

    public string? Register(string username, string password)
    {
        // TODO: assert username doesn't contain colons
        HttpRequestMessage request = new HttpRequestMessage()
        {
            RequestUri = new Uri("auth", UriKind.Relative),
            Method = HttpMethod.Post
        };

        string plaintext = $"{username}:{password}";
        byte[] utf8 = Encoding.UTF8.GetBytes(plaintext);
        string base64 = Convert.ToBase64String(utf8);
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", base64);
        Console.WriteLine($"Expect: {base64}");

        HttpResponseMessage response;
        try
        {
            response = _client.Send(request);
        }
        catch (Exception e)
        {
            Console.Error.WriteLine($"ERROR: {e.Message}");
            return null;
        }


        Uri endpoint = new Uri("http://localhost:8080/");
        CookieCollection cookies = _cookies.GetCookies(endpoint);

        string? sessionToken = null;
        foreach (Cookie cookie in cookies)
        {
            if (cookie.Name == "SessionToken")
            {
                sessionToken = cookie.Value;
            }
        }

        return sessionToken;
    }

    public void Login(string username, string password)
    {

    }

    public Dictionary<string, Package>? GetPackages()
    {
        HttpRequestMessage request = new()
        {
            RequestUri = new Uri("packages/c", UriKind.Relative),
            Method = HttpMethod.Get
        };

        HttpResponseMessage response;
        try
        {
            response = _client.Send(request);
        }
        catch (Exception e)
        {
            Console.Error.WriteLine($"ERROR: {e.Message}");
            return null;
        }

        var stream = response.Content.ReadAsStream();

        JsonSerializerOptions deserializeOptions = new()
        {
            IncludeFields = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };

        var maybePackages = JsonSerializer.Deserialize<Dictionary<string, Package>>(stream, deserializeOptions);
        if (maybePackages == null)
        {
            Console.Error.WriteLine("ERROR: Bad JSON.");
        }

        return maybePackages;
    }

    public void PublishPackage(string token, PackagePublish package)
    {
        JsonSerializerOptions serializeOptions = new()
        {
            IncludeFields = true
        };

        string content = JsonSerializer.Serialize(package, serializeOptions);

        HttpRequestMessage request = new();
        request.Method = HttpMethod.Post;
        request.RequestUri = new Uri("publish/package", UriKind.Relative);
        request.Content = new StringContent(content, Encoding.UTF8, "application/json");

        _client.Send(request);
    }

    public void PublishPackageVersion(string token, PackageVersionPublish package)
    {
        JsonSerializerOptions serializeOptions = new()
        {
            IncludeFields = true
        };

        string content = JsonSerializer.Serialize(package, serializeOptions);

        HttpRequestMessage request = new();
        request.Method = HttpMethod.Post;
        request.RequestUri = new Uri("publish/version", UriKind.Relative);
        request.Content = new StringContent(content, Encoding.UTF8, "application/json");

        _client.Send(request);
    }
}