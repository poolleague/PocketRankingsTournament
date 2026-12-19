using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using PocketRankingsTournament.Models;
using PocketRankingsTournament.Security;

namespace PocketRankingsTournament.Tests;

public sealed class ProfileProjectionSecurityTests
{
    [Fact]
    public void SignerBindsExactInstallationEventAndBody()
    {
        using var rsa = RSA.Create(2048);
        var options = Options(rsa);
        var signer = new TournamentProfileProjectionSigner(options);
        var eventId = Guid.NewGuid();
        var body = Encoding.UTF8.GetBytes("{\"fictional\":true}");
        var token = signer.Sign(eventId, body, DateTimeOffset.UtcNow);
        var parts = token.Split('.');

        Assert.Equal(3, parts.Length);
        using var payload = JsonDocument.Parse(Decode(parts[1]));
        Assert.Equal("room-one", payload.RootElement.GetProperty("installation").GetString());
        Assert.Equal(eventId, payload.RootElement.GetProperty("event_id").GetGuid());
        Assert.Equal(Base64Url(SHA256.HashData(body)), payload.RootElement.GetProperty("body_sha256").GetString());
        Assert.True(rsa.VerifyData(Encoding.ASCII.GetBytes($"{parts[0]}.{parts[1]}"), Decode(parts[2]), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));
    }

    [Fact]
    public void EnabledOptionsRejectInsecureProductionDestination()
    {
        using var rsa = RSA.Create(2048);
        var configuration = Configuration(rsa, "http://profiles.example.test/internal/integrations/tournament/v1/events");
        var options = new TournamentProfileProjectionOptions(configuration, new TestEnvironment { EnvironmentName = Environments.Production });
        Assert.Contains("HTTPS", options.ValidationError);
    }

    [Fact]
    public void ProjectionSchemaDoesNotDuplicatePersonId()
    {
        var sql = File.ReadAllText(Path.Combine(FindRoot(), "src", "PocketRankingsTournament", "Database", "008_player_profile_projection.sql"));
        Assert.Contains("person_link_id bigint NOT NULL", sql);
        Assert.Contains("ON DELETE CASCADE", sql);
        Assert.DoesNotContain("person_uuid", sql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("email", sql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("private_key", sql, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void SingleEliminationProjectsEveryFinisherWithSharedSemifinalPlacement()
    {
        var a = new Participant(Guid.NewGuid(), "A");
        var b = new Participant(Guid.NewGuid(), "B");
        var c = new Participant(Guid.NewGuid(), "C");
        var d = new Participant(Guid.NewGuid(), "D");
        BracketMatch Match(string id, int round, Participant winner, Participant loser) =>
            new(id, "Winners", round, 1, id, winner, loser, 5, 3, MatchStatus.Complete, WinnerId: winner.Id);
        var competition = new Competition(Guid.NewGuid(), "Open", PoolDiscipline.EightBall, "8-ball",
            CompetitionFormat.SingleElimination, EntrantType.Singles, 5, null, false, "", [a,b,c,d],
            [new("R1","Semifinals","Winners",1,[Match("A",1,a,c),Match("B",1,b,d)]),
             new("R2","Final","Winners",2,[Match("F",2,a,b)])], CompetitionStatus.Complete);
        var placements = TournamentProfileResultPlacements.Calculate(competition);
        Assert.Equal(4, placements.Count);
        Assert.Equal(1, placements.Single(row => row.Entrant.Id == a.Id).Place);
        Assert.Equal(2, placements.Single(row => row.Entrant.Id == b.Id).Place);
        Assert.Equal(2, placements.Count(row => row.Place == 3));
    }

    private static TournamentProfileProjectionOptions Options(RSA rsa) => new(Configuration(rsa, "http://profiles.example.test/internal/integrations/tournament/v1/events"), new TestEnvironment());
    private static IConfiguration Configuration(RSA rsa, string destination) => new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
    {
        ["PlayerProfileProjection:Enabled"] = "true",
        ["PlayerProfileProjection:Destination"] = destination,
        ["PlayerProfileProjection:PrivateKeyPem"] = rsa.ExportPkcs8PrivateKeyPem(),
        ["PlayerProfileProjection:KeyId"] = "room-one-2026-1",
        ["PlayerProfileProjection:SourceLabel"] = "Room One Tournament",
        ["Installation:Key"] = "room-one"
    }).Build();

    private static byte[] Decode(string value)
    {
        value = value.Replace('-', '+').Replace('_', '/');
        return Convert.FromBase64String(value.PadRight(value.Length + (4 - value.Length % 4) % 4, '='));
    }
    private static string Base64Url(byte[] value) => Convert.ToBase64String(value).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    private static string FindRoot() { var directory = new DirectoryInfo(AppContext.BaseDirectory); while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "PocketRankingsTournament.slnx"))) directory = directory.Parent; return directory?.FullName ?? throw new DirectoryNotFoundException(); }

    private sealed class TestEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ApplicationName { get; set; } = "PocketRankingsTournament.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
