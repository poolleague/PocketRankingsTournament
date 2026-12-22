using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using PocketRankingsTournament.Models;

namespace PocketRankingsTournament.Security;

// The installation owns separate browser-state hashing and private access-request signing credentials.
public sealed class TournamentOrganizerAccessOptions
{
    public TournamentOrganizerAccessOptions(IConfiguration configuration, IHostEnvironment environment)
    {
        Enabled = configuration.GetValue<bool>("OrganizerAccess:Enabled");
        ConnectUrl = configuration["OrganizerAccess:AccountConnectUrl"] ?? "";
        CheckUrl = configuration["OrganizerAccess:AccountCheckUrl"] ?? "";
        Installation = configuration["Installation:Key"] ?? "";
        PublicKeyPem = configuration["AccountIdentity:PublicKeyPem"] ?? "";
        PrivateKeyPem = configuration["OrganizerAccess:PrivateKeyPem"] ?? "";
        KeyId = Guid.TryParse(configuration["OrganizerAccess:KeyId"], out var keyId) ? keyId : Guid.Empty;
        HashKey = configuration["OrganizerAccess:HashKey"] ?? "";
        Development = environment.IsDevelopment();
    }

    public bool Enabled { get; }
    public string ConnectUrl { get; }
    public string CheckUrl { get; }
    public string Installation { get; }
    public string PublicKeyPem { get; }
    public string PrivateKeyPem { get; }
    public Guid KeyId { get; }
    public string HashKey { get; }
    public bool Development { get; }

    public string? ValidationError => !Enabled ? null :
        !ValidUrl(ConnectUrl, "/organizer-access/connect") || !ValidUrl(CheckUrl, "/internal/organizer-access/check")
            ? "Organizer access requires fixed Account connect and private check URLs." :
        string.Equals(new Uri(ConnectUrl).Host, new Uri(CheckUrl).Host, StringComparison.OrdinalIgnoreCase)
            ? "Organizer access requires a private Account check hostname distinct from the public connect hostname." :
        !Regex.IsMatch(Installation, "^[a-z0-9](?:[a-z0-9-]{1,38}[a-z0-9])$") || KeyId == Guid.Empty
            ? "Organizer access requires a valid installation and key identifier." :
        !TournamentPlayerAccessOptions.TryReadHashKey(HashKey, out _) || string.IsNullOrWhiteSpace(PublicKeyPem)
            || string.IsNullOrWhiteSpace(PrivateKeyPem) ? "Organizer access requires its own hash and RSA key configuration." : null;

    private bool ValidUrl(string value, string path) => Uri.TryCreate(value, UriKind.Absolute, out var url)
        && (url.Scheme == Uri.UriSchemeHttps || (Development && url.Scheme == Uri.UriSchemeHttp))
        && url.AbsolutePath == path && url.Query == "" && url.Fragment == "" && url.UserInfo == "";
}

// A public challenge may travel through the redirect; the random browser secret and keyed hashes never do.
public sealed class OrganizerAccessSecurity(TournamentOrganizerAccessOptions options)
{
    public static string Encode(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+','-').Replace('/','_');
    public static string NewHandle() => Encode(RandomNumberGenerator.GetBytes(32));
    public static bool ValidHandle(string? value) => value is not null && Regex.IsMatch(value, "^[A-Za-z0-9_-]{43}$");
    public static string Challenge(string browserSecret) => Encode(SHA256.HashData(Encoding.UTF8.GetBytes(browserSecret)));
    public byte[] Hash(string purpose, string value) =>
        HMACSHA256.HashData(Convert.FromBase64String(options.HashKey), Encoding.UTF8.GetBytes($"{purpose}\n{value}"));

    public static bool MatchesChallenge(string browserSecret, string challenge) =>
        ValidHandle(browserSecret) && ValidHandle(challenge) &&
        CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(Challenge(browserSecret)), Encoding.ASCII.GetBytes(challenge));
}

// Reuses the Account signature parser with an independent purpose, exact installation, generation and browser challenge.
public sealed class TournamentOrganizerIdentityVerifier(TournamentOrganizerAccessOptions options)
{
    public bool TryVerify(string token, string challenge, DateTimeOffset now, out OrganizerIdentity identity)
    {
        identity = new(Guid.Empty, "", Guid.Empty, 0, default);
        if (!options.Enabled || options.ValidationError is not null || !OrganizerAccessSecurity.ValidHandle(challenge) ||
            !TournamentPlayerIdentityVerifier.TryReadSignedPayload(token, options.PublicKeyPem, out var payload)) return false;
        using (payload)
        {
            try
            {
                var root = payload.RootElement;
                if (root.GetProperty("iss").GetString() != "pocketrankings-account" ||
                    root.GetProperty("aud").GetString() != "tournament" ||
                    root.GetProperty("purpose").GetString() != "tournament_organizer_access" ||
                    root.GetProperty("access").GetString() != "entitled" ||
                    root.GetProperty("installation").GetString() != options.Installation ||
                    root.GetProperty("state").GetString() != challenge ||
                    !Guid.TryParse(root.GetProperty("sub").GetString(), out var personId) || personId == Guid.Empty ||
                    !Guid.TryParse(root.GetProperty("jti").GetString(), out var handoff) || handoff == Guid.Empty) return false;
                var name = root.GetProperty("name").GetString()?.Trim() ?? "";
                var generation = root.GetProperty("generation").GetInt64();
                var issued = DateTimeOffset.FromUnixTimeSeconds(root.GetProperty("iat").GetInt64());
                var expires = DateTimeOffset.FromUnixTimeSeconds(root.GetProperty("exp").GetInt64());
                if (name.Length is < 1 or > 160 || generation < 1 || issued > now.AddSeconds(5) ||
                    expires <= now || expires <= issued || expires > issued.AddMinutes(5)) return false;
                identity = new(personId, name, handoff, generation, expires);
                return true;
            }
            catch (Exception exception) when (exception is JsonException or KeyNotFoundException or FormatException or ArgumentOutOfRangeException or InvalidOperationException)
            {
                return false;
            }
        }
    }
}

public enum OrganizerDecision { Allowed, Denied, Unavailable }

// A fresh signed, short-lived backend request is made for each protected operation. Timeouts, redirects and all unexpected responses fail closed.
public sealed class OrganizerAccessClient(TournamentOrganizerAccessOptions options, IHttpClientFactory clients)
{
    public async Task<OrganizerDecision> CheckAsync(Guid personId, Guid handoffId, long generation, CancellationToken cancellationToken)
    {
        if (!options.Enabled || options.ValidationError is not null) return OrganizerDecision.Unavailable;
        var request = new OrganizerAccessRequest(options.Installation, options.KeyId, personId, generation, handoffId,
            DateTimeOffset.UtcNow.ToUnixTimeSeconds(), Guid.NewGuid());
        try
        {
            using var rsa = RSA.Create();
            rsa.ImportFromPem(options.PrivateKeyPem);
            using var message = new HttpRequestMessage(HttpMethod.Post, options.CheckUrl);
            message.Content = JsonContent.Create(request);
            message.Headers.Add("X-PR-Organizer-Signature", Convert.ToBase64String(
                rsa.SignData(Canonical(request), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)));
            using var response = await clients.CreateClient("OrganizerAccess").SendAsync(message, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            return response.StatusCode switch
            {
                HttpStatusCode.NoContent => OrganizerDecision.Allowed,
                HttpStatusCode.Forbidden => OrganizerDecision.Denied,
                _ => OrganizerDecision.Unavailable
            };
        }
        catch (Exception exception) when (exception is HttpRequestException or OperationCanceledException or CryptographicException or ArgumentException)
        {
            return OrganizerDecision.Unavailable;
        }
    }

    public static byte[] Canonical(OrganizerAccessRequest request) => Encoding.UTF8.GetBytes(FormattableString.Invariant(
        $"pocketrankings-organizer-access-v1\n{request.Installation}\n{request.KeyId:D}\n{request.PersonId:D}\n{request.Generation}\n{request.HandoffId:D}\n{request.IssuedAt}\n{request.Nonce:D}"));
}
