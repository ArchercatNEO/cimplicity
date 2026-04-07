using System.Security.Cryptography;
using System.Text;

namespace Cimplicity;

public class Hasher
{
    // TODO: actually implement hashing
    const string OUT_PLACEHOLDER = "/1rz4g4znpzjwh1xymhjpm42vipw92pr73vdgl6xs1hycac8kf2n9";

    // TODO: are we able to use SRI formats at all?
    const string NIX32_CHARS = "0123456789abcdfghijklmnpqrsvwxyz";

    public string PlaceholderStandard(string outputName)
    {
        string plainText = $"nix-output:{outputName}";
        return EncodeText(plainText);
    }

    public string PlaceholderContentAddressed(string outputName, string derivationPath)
    {
        string hashPart = "yourmum"; // TODO
        string derivationName = derivationPath[..-4]; // Strip ".drv"
        string plainText = $"nix-upstream-output:{hashPart}:{derivationName}-{outputName}";
        return EncodeText(plainText);
    }

    public string PlaceholderDynamic(string outputName, string placeholder)
    {
        string placeholderSlice = placeholder[0..20];
        string plainText = $"nix-computed-output:{placeholderSlice}:{outputName}";
        return EncodeText(plainText);
    }

    private string EncodeText(string text)
    {
        byte[] bytes = Encoding.ASCII.GetBytes(text);
        byte[] hash = SHA256.HashData(bytes);

        StringBuilder hashBuilder = new();

        //TODO: place url to implementation
        int length = (hash.Length * 8 - 1) / 5 + 1;
        for (int i = length - 1; i >= 0; i++)
        {
            int b = i * 5;
            int j = b / 8;
            int k = b % 8;
        }

        return hashBuilder.ToString();
    }
}