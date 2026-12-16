using System.Security.Cryptography;
using System.Text;

namespace CalculoDespesas.Domain.Mcp;

public static class PkceOAuthHelper
{
    public static string GerarTokenSeguro(int bytes = 32)
    {
        var buf = RandomNumberGenerator.GetBytes(bytes);
        return Base64UrlEncode(buf);
    }

    public static string HashSha256Hex(string valor)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(valor));
        return Convert.ToHexStringLower(hash);
    }

    public static string CalcularCodeChallengeS256(string codeVerifier)
    {
        var hash = SHA256.HashData(Encoding.ASCII.GetBytes(codeVerifier));
        return Base64UrlEncode(hash);
    }

    public static bool ValidarPkceS256(string? codeVerifier, string? codeChallengeEsperado)
    {
        if (string.IsNullOrWhiteSpace(codeVerifier) || string.IsNullOrWhiteSpace(codeChallengeEsperado))
            return false;

        if (codeVerifier.Length < 43 || codeVerifier.Length > 128)
            return false;

        foreach (char c in codeVerifier)
        {
            bool valido = (c >= 'A' && c <= 'Z') ||
                          (c >= 'a' && c <= 'z') ||
                          (c >= '0' && c <= '9') ||
                          c is '-' or '.' or '_' or '~';
            if (!valido) return false;
        }

        var calculado = CalcularCodeChallengeS256(codeVerifier);
        var a = Encoding.UTF8.GetBytes(calculado);
        var b = Encoding.UTF8.GetBytes(codeChallengeEsperado.Trim());
        return a.Length == b.Length && CryptographicOperations.FixedTimeEquals(a, b);
    }

    public static bool RedirectUriPermitida(string? uri)
    {
        if (string.IsNullOrWhiteSpace(uri) || uri.Contains('#'))
            return false;

        if (!Uri.TryCreate(uri.Trim(), UriKind.Absolute, out var parsed))
            return false;

        if (string.Equals(parsed.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            return true;

        if (string.Equals(parsed.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase))
            return string.Equals(parsed.Host, "localhost", StringComparison.OrdinalIgnoreCase) ||
                   parsed.Host == "127.0.0.1";

        return false;
    }

    private static string Base64UrlEncode(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
