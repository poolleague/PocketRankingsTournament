using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using PocketRankingsTournament.Security;

namespace PocketRankingsTournament.Tests;

public sealed class PlayerRegistrationIdentityTests
{
    [Fact]
    public void AcceptsCurrentInstallationBoundFreePlayerProof()
    {
        using var rsa = RSA.Create(2048);
        var now = DateTimeOffset.UtcNow;
        var verifier = CreateVerifier(rsa, "room-one");

        Assert.True(verifier.TryVerify(Token(rsa, now, "room-one"), now, out var identity));
        Assert.Equal("Player One", identity.DisplayName);
        Assert.Equal("room-one", identity.InstallationKey);
    }

    [Theory]
    [InlineData("wrong-room", "tournament_player_registration", "player_free")]
    [InlineData("room-one", "product_access", "player_free")]
    [InlineData("room-one", "tournament_player_registration", "entitled")]
    public void RejectsWrongInstallationPurposeOrAccess(string installation, string purpose, string access)
    {
        using var rsa = RSA.Create(2048);
        var now = DateTimeOffset.UtcNow;
        Assert.False(CreateVerifier(rsa, "room-one").TryVerify(Token(rsa, now, installation, purpose, access), now, out _));
    }

    [Fact]
    public void RejectsExpiredOrTamperedProof()
    {
        using var rsa = RSA.Create(2048);
        var now = DateTimeOffset.UtcNow;
        var verifier = CreateVerifier(rsa, "room-one");
        Assert.False(verifier.TryVerify(Token(rsa, now.AddMinutes(-10), "room-one"), now, out _));
        var token = Token(rsa, now, "room-one");
        // Change a full signature sextet; the final base64url padding bits may decode to the same bytes.
        var signatureStart = token.LastIndexOf('.') + 1;
        var changedSignatureCharacter = token[signatureStart] == 'A' ? 'B' : 'A';
        var tampered = token[..signatureStart] + changedSignatureCharacter + token[(signatureStart + 1)..];
        Assert.False(verifier.TryVerify(tampered, now, out _));
    }

    [Fact]
    public void RejectsSignedProofWithWrongJsonTypesWithoutThrowing()
    {
        using var rsa = RSA.Create(2048);
        var now = DateTimeOffset.UtcNow;
        var header = JsonSerializer.Serialize(new { alg = "RS256", typ = "JWT", kid = "account-1" });
        var payload = JsonSerializer.Serialize(new
        {
            iss = "pocketrankings-account",
            sub = Guid.NewGuid().ToString(),
            aud = "tournament",
            name = "Player One",
            purpose = "tournament_player_registration",
            installation = "room-one",
            access = "player_free",
            iat = "not-a-number",
            exp = now.AddMinutes(5).ToUnixTimeSeconds(),
            jti = Guid.NewGuid().ToString()
        });

        Assert.False(CreateVerifier(rsa, "room-one").TryVerify(SignedToken(rsa, header, payload), now, out _));
    }

    [Fact]
    public void SchemaKeepsPlayerSessionsAndReplayStateHashedAndProductLocal()
    {
        var root = FindRoot();
        var sql = File.ReadAllText(Path.Combine(root, "src", "PocketRankingsTournament", "Database", "007_account_player_registration.sql"));
        Assert.Contains("state_hash bytea", sql);
        Assert.Contains("session_hash bytea", sql);
        Assert.Contains("UNIQUE (competition_id, person_link_id)", sql);
        Assert.Contains("ON DELETE SET NULL", sql);
        Assert.Contains("ON DELETE CASCADE", sql);
        Assert.DoesNotContain("email", sql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("password", sql, StringComparison.OrdinalIgnoreCase);
    }

    private static TournamentPlayerIdentityVerifier CreateVerifier(RSA rsa, string installation)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["PlayerAccess:Enabled"] = "true",
            ["PlayerAccess:AccountConnectUrl"] = "http://account.example.test/Account/Connect",
            ["PlayerAccess:HashKey"] = Convert.ToBase64String(Enumerable.Range(1, 32).Select(value => (byte)value).ToArray()),
            ["Installation:Key"] = installation,
            ["AccountIdentity:PublicKeyPem"] = rsa.ExportSubjectPublicKeyInfoPem()
        }).Build();
        return new TournamentPlayerIdentityVerifier(new TournamentPlayerAccessOptions(configuration, new TestEnvironment()));
    }

    private static string Token(RSA rsa, DateTimeOffset issuedAt, string installation, string purpose = "tournament_player_registration", string access = "player_free")
    {
        var header = JsonSerializer.Serialize(new { alg = "RS256", typ = "JWT", kid = "account-1" });
        var payload = JsonSerializer.Serialize(new
        {
            iss = "pocketrankings-account",
            sub = Guid.NewGuid().ToString(),
            aud = "tournament",
            name = "Player One",
            purpose,
            installation,
            access,
            iat = issuedAt.ToUnixTimeSeconds(),
            exp = issuedAt.AddMinutes(5).ToUnixTimeSeconds(),
            jti = Guid.NewGuid().ToString()
        });
        return SignedToken(rsa, header, payload);
    }

    private static string SignedToken(RSA rsa, string header, string payload)
    {
        var unsigned = $"{Encode(Encoding.UTF8.GetBytes(header))}.{Encode(Encoding.UTF8.GetBytes(payload))}";
        return $"{unsigned}.{Encode(rsa.SignData(Encoding.UTF8.GetBytes(unsigned), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1))}";
    }

    private static string Encode(byte[] value) => Convert.ToBase64String(value).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static string FindRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "PocketRankingsTournament.slnx"))) directory = directory.Parent;
        return directory?.FullName ?? throw new DirectoryNotFoundException();
    }

    private sealed class TestEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ApplicationName { get; set; } = "PocketRankingsTournament.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
