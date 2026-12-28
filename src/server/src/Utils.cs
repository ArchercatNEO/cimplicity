using System.Net;
using System.Text;

namespace Cimplicity.Server;

public static class Utils
{
    public static (string, string) ExtractHeader(string? authorization)
    {
        if (authorization == null)
        {
            throw new ColdStorageException(HttpStatusCode.BadRequest, "Authentication headers missing.");
        }

        string[] sections = authorization.Split(' ');
        if (sections[0] != "Basic")
        {
            throw new ColdStorageException(HttpStatusCode.BadRequest, "Server only supports Basic HTTP authentication.");
        }

        string base64 = sections[1];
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
            throw new ColdStorageException(HttpStatusCode.BadRequest, "Invalid Basic HTTP authentication formatting.");
        }

        string username = plaintext.Substring(0, index);
        string password = plaintext.Substring(index);
        return (username, password);
    }
}