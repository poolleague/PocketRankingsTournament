using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using PocketRankingsTournament.Models;

namespace PocketRankingsTournament.Security;

// Validates the fixed Account origin and secrets required for replay-safe player registration.
public sealed class TournamentPlayerAccessOptions
{
    private readonly bool development;

    public TournamentPlayerAccessOptions(IConfiguration configuration, IHostEnvironment environment)
    {
        Enabled = configuration.GetValue<bool>("PlayerAccess:Enabled");
        AccountConnectUrl = configuration["PlayerAccess:AccountConnectUrl"]?.Trim() ?? "";
        InstallationKey = configuration["Installation:Key"]?.Trim() ?? "";
        AccountPublicKeyPem = configuration["AccountIdentity:PublicKeyPem"]?.Trim() ?? "";
        HashKey = configuration["PlayerAccess:HashKey"]?.Trim() ?? "";
        development = environment.IsDevelopment();
    }

    public bool Enabled { get; }
    public string AccountConnectUrl { get; }
    public string InstallationKey { get; }
    public string AccountPublicKeyPem { get; }
    public string HashKey { get; }

    public string? ValidationError => !Enabled ? null :
        !Uri.TryCreate(AccountConnectUrl, UriKind.Absolute, out var accountUrl) ? "PlayerAccess:AccountConnectUrl must be absolute." :
        !development && accountUrl.Scheme != Uri.UriSchemeHttps ? "PlayerAccess:AccountConnectUrl must use HTTPS outside Development." :
        string.IsNullOrWhiteSpace(InstallationKey) ? "Installation:Key is required when player access is enabled." :
        string.IsNullOrWhiteSpace(AccountPublicKeyPem) ? "AccountIdentity:PublicKeyPem is required when player access is enabled." :
        !TryReadHashKey(HashKey, out _) ? "PlayerAccess:HashKey must be a base64-encoded value of at least 32 bytes." : null;

    // Keeps key parsing identical for startup validation and runtime hashing.
    public static bool TryReadHashKey(string value, out byte[] key)
    {
        key = [];
        try
        {
            key = Convert.FromBase64String(value);
            return key.Length >= 32;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}

// Creates random browser handles while retaining only purpose-separated keyed hashes in PostgreSQL.
public sealed class TournamentPlayerAccessSecurity
{
    private readonly byte[] key;

    public TournamentPlayerAccessSecurity(TournamentPlayerAccessOptions options)
    {
        if (!TournamentPlayerAccessOptions.TryReadHashKey(options.HashKey, out key)) key = RandomNumberGenerator.GetBytes(32);
    }

    public string CreateHandle() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    public byte[] Hash(string purpose, string value)
    {
        using var hmac = new HMACSHA256(key);
        return hmac.ComputeHash(Encoding.UTF8.GetBytes($"{purpose}\n{value}"));
    }
}

// Verifies Account proofs locally so an Account outage cannot break public Tournament reads or existing registrations.
public sealed class TournamentPlayerIdentityVerifier
{
    private const string ExpectedKeyId = "account-1";
    private readonly TournamentPlayerAccessOptions options;

    public TournamentPlayerIdentityVerifier(TournamentPlayerAccessOptions options) => this.options = options;

    public bool TryVerify(string token, DateTimeOffset now, out TournamentPlayerIdentity identity)
    {
        identity = new TournamentPlayerIdentity(Guid.Empty, Guid.Empty, "", "", default, default);
        if (!options.Enabled || options.ValidationError is not null) return false;
        if (!TryReadSignedPayload(token, options.AccountPublicKeyPem, out var payload)) return false;
        using var verified = payload;
        try
        {
            var root = payload.RootElement;
            if (root.GetProperty("iss").GetString() != "pocketrankings-account"
                || root.GetProperty("aud").GetString() != "tournament"
                || root.GetProperty("purpose").GetString() != "tournament_player_registration"
                || root.GetProperty("access").GetString() != "player_free"
                || root.GetProperty("installation").GetString() != options.InstallationKey
                || !Guid.TryParse(root.GetProperty("sub").GetString(), out var personId)
                || !Guid.TryParse(root.GetProperty("jti").GetString(), out var tokenId)) return false;
            var displayName = root.GetProperty("name").GetString()?.Trim() ?? "";
            var issuedAt = DateTimeOffset.FromUnixTimeSeconds(root.GetProperty("iat").GetInt64());
            var expiresAt = DateTimeOffset.FromUnixTimeSeconds(root.GetProperty("exp").GetInt64());
            if (displayName.Length is < 1 or > 160 || issuedAt > now.AddMinutes(1) || expiresAt <= now || expiresAt > issuedAt.AddMinutes(5)) return false;
            identity = new TournamentPlayerIdentity(personId, tokenId, displayName, options.InstallationKey, issuedAt, expiresAt);
            return true;
        }
        catch (Exception exception) when (exception is JsonException or KeyNotFoundException or CryptographicException or FormatException or ArgumentOutOfRangeException or InvalidOperationException)
        {
            return false;
        }
    }

    // Shares only signature/header parsing; each receiver still requires its own signed purpose and access claims.
    internal static bool TryReadSignedPayload(string token, string publicKeyPem, out JsonDocument payload)
    {
        payload = null!;
        if (string.IsNullOrWhiteSpace(token) || token.Length > 12000) return false;
        var parts = token.Split('.');
        if (parts.Length != 3 || !TryDecode(parts[0], out var headerBytes) || !TryDecode(parts[1], out var payloadBytes) || !TryDecode(parts[2], out var signature)) return false;
        try
        {
            using var header = JsonDocument.Parse(headerBytes);
            if (header.RootElement.GetProperty("alg").GetString() != "RS256"
                || header.RootElement.GetProperty("typ").GetString() != "JWT"
                || header.RootElement.GetProperty("kid").GetString() != ExpectedKeyId) return false;
            using var rsa = RSA.Create();
            rsa.ImportFromPem(publicKeyPem);
            if (rsa.KeySize < 2048 || !rsa.VerifyData(Encoding.UTF8.GetBytes($"{parts[0]}.{parts[1]}"), signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)) return false;
            payload = JsonDocument.Parse(payloadBytes);
            return true;
        }
        catch (Exception exception) when (exception is JsonException or KeyNotFoundException or CryptographicException or FormatException or ArgumentException or InvalidOperationException)
        {
            return false;
        }
    }

    private static bool TryDecode(string value, out byte[] bytes)
    {
        bytes = [];
        try
        {
            var padded = value.Replace('-', '+').Replace('_', '/');
            padded += new string('=', (4 - padded.Length % 4) % 4);
            bytes = Convert.FromBase64String(padded);
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
