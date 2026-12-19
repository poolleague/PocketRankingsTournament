using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace PocketRankingsTournament.Security;

// Validates the fixed destination and per-installation signing material before projection can be enabled.
public sealed class TournamentProfileProjectionOptions
{
    private readonly bool development;

    public TournamentProfileProjectionOptions(IConfiguration configuration, IHostEnvironment environment)
    {
        Enabled = configuration.GetValue<bool>("PlayerProfileProjection:Enabled");
        Destination = configuration["PlayerProfileProjection:Destination"]?.Trim() ?? "";
        PrivateKeyPem = configuration["PlayerProfileProjection:PrivateKeyPem"]?.Trim() ?? "";
        KeyId = configuration["PlayerProfileProjection:KeyId"]?.Trim() ?? "";
        InstallationKey = configuration["Installation:Key"]?.Trim() ?? "";
        SourceLabel = configuration["PlayerProfileProjection:SourceLabel"]?.Trim() ?? "";
        development = environment.IsDevelopment();
    }

    public bool Enabled { get; }
    public string Destination { get; }
    public string PrivateKeyPem { get; }
    public string KeyId { get; }
    public string InstallationKey { get; }
    public string SourceLabel { get; }

    public string? ValidationError => !Enabled ? null :
        !Uri.TryCreate(Destination, UriKind.Absolute, out var destination) ? "PlayerProfileProjection:Destination must be absolute." :
        !development && destination.Scheme != Uri.UriSchemeHttps ? "PlayerProfileProjection:Destination must use HTTPS outside Development." :
        !System.Text.RegularExpressions.Regex.IsMatch(InstallationKey, "^[a-z0-9](?:[a-z0-9-]{1,98}[a-z0-9])$") ? "Installation:Key must be a safe 3-100 character slug." :
        !System.Text.RegularExpressions.Regex.IsMatch(KeyId, "^[A-Za-z0-9._-]{1,80}$") ? "PlayerProfileProjection:KeyId is invalid." :
        SourceLabel.Length is < 1 or > 100 ? "PlayerProfileProjection:SourceLabel must be 1-100 characters." :
        !CanImportPrivateKey(PrivateKeyPem) ? "PlayerProfileProjection:PrivateKeyPem must contain an RSA private key." : null;

    private static bool CanImportPrivateKey(string pem)
    {
        try { using var rsa = RSA.Create(); rsa.ImportFromPem(pem); return rsa.ExportParameters(true).D is not null; }
        catch (Exception exception) when (exception is ArgumentException or CryptographicException) { return false; }
    }
}

// Signs a body-bound, five-minute attempt proof so retries never expose or persist a usable token.
public sealed class TournamentProfileProjectionSigner(TournamentProfileProjectionOptions options)
{
    public string Sign(Guid eventId, ReadOnlySpan<byte> body, DateTimeOffset now)
    {
        if (!options.Enabled || options.ValidationError is not null) throw new InvalidOperationException("Player Profile projection signing is unavailable.");
        var header = JsonSerializer.SerializeToUtf8Bytes(new { alg = "RS256", typ = "JWT", kid = options.KeyId });
        var bodyHash = Base64Url(SHA256.HashData(body));
        var payload = JsonSerializer.SerializeToUtf8Bytes(new
        {
            iss = "pocketrankings-tournament",
            aud = "player-profile-events",
            purpose = "player_result_projection",
            installation = options.InstallationKey,
            event_id = eventId,
            body_sha256 = bodyHash,
            jti = Guid.NewGuid(),
            iat = now.ToUnixTimeSeconds(),
            exp = now.AddMinutes(5).ToUnixTimeSeconds()
        });
        var unsigned = $"{Base64Url(header)}.{Base64Url(payload)}";
        using var rsa = RSA.Create();
        rsa.ImportFromPem(options.PrivateKeyPem);
        var signature = rsa.SignData(Encoding.ASCII.GetBytes(unsigned), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        return $"{unsigned}.{Base64Url(signature)}";
    }

    private static string Base64Url(ReadOnlySpan<byte> value) => Convert.ToBase64String(value).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
