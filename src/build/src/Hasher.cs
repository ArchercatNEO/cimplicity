using System.Security.Cryptography;
using System.Text;

namespace Cimplicity.Build;

public class Hasher
{
    Dictionary<string, string> placeholdersCache;

    // TODO: are we able to use SRI formats at all?
    const string NIX32_CHARS = "0123456789abcdfghijklmnpqrsvwxyz";

    public Hasher()
    {
        placeholdersCache = new();
    }

    public string PlaceholderStandard(string outputName)
    {
        string plainText = $"nix-output:{outputName}";
        string? cypherText;
        if (placeholdersCache.TryGetValue(plainText, out cypherText))
        {
            return cypherText;
        }
        else
        {
            cypherText = EncodeText(plainText);
            string path = "/" + cypherText;
            placeholdersCache.Add(plainText, path);
            return path;
        }
    }

    public string PlaceholderContentAddressed(string derivationPath, string outputName)
    {
        string derivationHash = derivationPath.Substring(11, 32);
        string derivationName = derivationPath.Substring(44, derivationPath.Length - 4 - 44);
        string plainText;
        if (outputName == "out")
        {
            plainText = $"nix-upstream-output:{derivationHash}:{derivationName}";
        }
        else
        {
            plainText = $"nix-upstream-output:{derivationHash}:{derivationName}-{outputName}";
        }

        return "/" + EncodeText(plainText);
    }

    public string PlaceholderDynamic(string placeholder, string outputName, string output2)
    {
        string derivationHash = placeholder.Substring(11, 32);
        string derivationName = placeholder.Substring(44, placeholder.Length - 4 - 44);
        string plainText;
        if (outputName == "out")
        {
            plainText = $"nix-upstream-output:{derivationHash}:{derivationName}";
        }
        else
        {
            plainText = $"nix-upstream-output:{derivationHash}:{derivationName}-{outputName}";
        }

        // Reinterpret the string as a byte array.
        byte[] bytes = Encoding.ASCII.GetBytes(plainText);

        // Obtain information from SHA256 hashes
        byte[] xorInput = SHA256.HashData(bytes);
        Console.WriteLine(string.Join(" ", xorInput));

        byte[] xorOutput = new byte[20];
        for (int i = 0; i < xorInput.Length; i++)
        {
            xorOutput[i % 20] ^= xorInput[i];
        }

        string compressedPlaceholder = EncodeBytes(xorOutput);
        string plainText2 = $"nix-computed-output:{compressedPlaceholder}:{output2}";
        return "/" + EncodeText(plainText2);
    }

    private string EncodeText(string text)
    {
        // Reinterpret the string as a byte array.
        byte[] bytes = Encoding.ASCII.GetBytes(text);

        // Obtain information from SHA256 hashes
        byte[] hash = SHA256.HashData(bytes);
        int hashSize = 32;

        StringBuilder hashBuilder = new();

        //TODO: place url to implementation
        int length = (hashSize * 8 - 1) / 5 + 1;
        for (int n = length - 1; n >= 0; n--)
        {
            int b = n * 5;
            int i = b / 8;
            int j = b % 8;

            int highBits = 0;
            if (i >= hashSize - 1)
            {
                highBits = 0;
            }
            else
            {
                highBits = hash[i + 1] << (8 - j);
            }

            int lowBits = hash[i] >> j;
            int index = highBits | lowBits;

            char symbol = NIX32_CHARS[index & 0x1f];
            hashBuilder.Append(symbol);
        }

        return hashBuilder.ToString();
    }

    private string EncodeBytes(byte[] bytes)
    {
        int hashSize = 20;
        StringBuilder hashBuilder = new();

        //TODO: place url to implementation
        int length = (hashSize * 8 - 1) / 5 + 1;
        for (int n = length - 1; n >= 0; n--)
        {
            int b = n * 5;
            int i = b / 8;
            int j = b % 8;

            int highBits = 0;
            if (i >= hashSize - 1)
            {
                highBits = 0;
            }
            else
            {
                highBits = bytes[i + 1] << (8 - j);
            }

            int lowBits = bytes[i] >> j;
            int index = highBits | lowBits;

            char symbol = NIX32_CHARS[index & 0x1f];
            hashBuilder.Append(symbol);
        }

        return hashBuilder.ToString();
    }
}