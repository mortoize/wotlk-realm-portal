using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using RealmPortal.Contracts;
namespace RealmPortal.Native;

public static class WotlkCredentials
{
    private static readonly BigInteger Modulus = new(Convert.FromHexString("894B645E89E1535BBDAD5B8B290650530801B18EBFBF5E8FAB3C82872A3E9BB7"), true, true);
    public static string AccountName(string? name)
    {
        if (name is null || !Regex.IsMatch(name, @"\A[A-Za-z0-9_]{1,17}\z", RegexOptions.CultureInvariant)) throw new DemoException("Az accountnév 1–17 angol betű, szám vagy aláhúzás lehet.");
        return name.ToUpperInvariant();
    }
    public static void ValidatePassword(string? password, bool registration = false)
    {
        if (password is null || password.Length < (registration ? 8 : 1) || password.Length > 16 || password.Any(c => c < 32 || c > 126)) throw new DemoException(registration ? "A jelszó 8–16 nyomtatható ASCII karakter lehet." : "Érvénytelen account vagy jelszó.", registration ? 400 : 401);
    }
    public static byte[] Verifier(string account, string password, ReadOnlySpan<byte> salt)
    {
        if (salt.Length != 32) throw new ArgumentException("SRP salt must be 32 bytes.", nameof(salt));
        var identity = SHA1.HashData(Encoding.UTF8.GetBytes(account.ToUpperInvariant() + ":" + password.ToUpperInvariant()));
        Span<byte> combined = stackalloc byte[52]; salt.CopyTo(combined); identity.CopyTo(combined[32..]);
        var exponent = new BigInteger(SHA1.HashData(combined), true, false);
        var encoded = BigInteger.ModPow(7, exponent, Modulus).ToByteArray(true, false);
        var result = new byte[32]; encoded.CopyTo(result, 0); return result;
    }
    public static bool Verify(string account, string password, ReadOnlySpan<byte> salt, ReadOnlySpan<byte> expected) => salt.Length == 32 && expected.Length == 32 && CryptographicOperations.FixedTimeEquals(Verifier(account, password, salt), expected);

    public static byte[] TotpSecret(ReadOnlySpan<byte> stored,string masterSecret)
    {
        if(masterSecret.Length==0)return stored.ToArray();
        if(stored.Length<=24)throw new CryptographicException("Invalid encrypted TOTP secret.");
        var key=Convert.FromHexString(masterSecret.PadLeft(32,'0'));Array.Reverse(key);
        try{var plain=new byte[stored.Length-24];using var aes=new AesGcm(key,12);aes.Decrypt(stored.Slice(stored.Length-24,12),stored[..^24],stored[^12..],plain);return plain;}
        finally{CryptographicOperations.ZeroMemory(key);}
    }

    public static bool VerifyTotp(ReadOnlySpan<byte> secret, string? code, DateTimeOffset now)
    {
        if (code is null || code.Length != 6 || code.Any(c => c < '0' || c > '9') || secret.Length == 0) return false;
        for (var drift = -1; drift <= 1; drift++)
        {
            var counter = BitConverter.GetBytes(System.Net.IPAddress.HostToNetworkOrder(now.ToUnixTimeSeconds() / 30 + drift));
            var digest = HMACSHA1.HashData(secret, counter); var offset = digest[^1] & 15;
            var number = ((digest[offset] & 127) << 24) | (digest[offset + 1] << 16) | (digest[offset + 2] << 8) | digest[offset + 3];
            var candidate = (number % 1_000_000).ToString("D6", System.Globalization.CultureInfo.InvariantCulture);
            if (CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(candidate), Encoding.ASCII.GetBytes(code))) return true;
        }
        return false;
    }
}
