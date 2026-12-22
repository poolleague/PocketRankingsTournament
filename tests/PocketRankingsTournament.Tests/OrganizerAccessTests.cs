using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using PocketRankingsTournament.Models;
using PocketRankingsTournament.Security;

namespace PocketRankingsTournament.Tests;

public sealed class OrganizerAccessTests
{
    [Fact]
    public void BrowserSecretIsRequiredForPublicChallenge()
    {
        var secret = OrganizerAccessSecurity.NewHandle();
        var challenge = OrganizerAccessSecurity.Challenge(secret);
        Assert.NotEqual(secret,challenge);
        Assert.True(OrganizerAccessSecurity.MatchesChallenge(secret,challenge));
        Assert.False(OrganizerAccessSecurity.MatchesChallenge(challenge,challenge));
        Assert.False(OrganizerAccessSecurity.MatchesChallenge(OrganizerAccessSecurity.NewHandle(),challenge));
    }

    [Theory]
    [InlineData("tournament_organizer_access","room-one","entitled","tournament",true)]
    [InlineData("tournament_player_registration","room-one","player_free","tournament",false)]
    [InlineData("tournament_organizer_access","room-two","entitled","tournament",false)]
    [InlineData("tournament_organizer_access","room-one","player_free","tournament",false)]
    [InlineData("tournament_organizer_access","room-one","entitled","player_profile",false)]
    public void OrganizerProofCannotCrossRoleAudienceOrInstallation(string purpose,string installation,string access,string audience,bool expected)
    {
        using var rsa=RSA.Create(2048);
        var options=Options(rsa);
        var verifier=new TournamentOrganizerIdentityVerifier(options);
        var challenge=OrganizerAccessSecurity.Challenge(OrganizerAccessSecurity.NewHandle());
        var now=DateTimeOffset.UtcNow;
        var token=Token(rsa,now,purpose,installation,access,audience,challenge,3);
        Assert.Equal(expected,verifier.TryVerify(token,challenge,now,out _));
        Assert.False(verifier.TryVerify(token,OrganizerAccessSecurity.NewHandle(),now,out _));
    }

    [Fact]
    public void RejectsExpiredTamperedAndUngeneratedProof()
    {
        using var rsa=RSA.Create(2048);
        var challenge=OrganizerAccessSecurity.NewHandle();
        var now=DateTimeOffset.UtcNow;
        var verifier=new TournamentOrganizerIdentityVerifier(Options(rsa));
        var valid=Token(rsa,now,"tournament_organizer_access","room-one","entitled","tournament",challenge,1);
        Assert.True(verifier.TryVerify(valid,challenge,now,out _));
        Assert.False(verifier.TryVerify(valid,challenge,now.AddMinutes(6),out _));
        Assert.False(verifier.TryVerify(valid[..^4]+"aaaa",challenge,now,out _));
        Assert.False(verifier.TryVerify(Token(rsa,now,"tournament_organizer_access","room-one","entitled","tournament",challenge,0),challenge,now,out _));
    }

    [Theory]
    [InlineData(HttpStatusCode.NoContent,OrganizerDecision.Allowed)]
    [InlineData(HttpStatusCode.Forbidden,OrganizerDecision.Denied)]
    [InlineData(HttpStatusCode.ServiceUnavailable,OrganizerDecision.Unavailable)]
    [InlineData(HttpStatusCode.Redirect,OrganizerDecision.Unavailable)]
    [InlineData(HttpStatusCode.OK,OrganizerDecision.Unavailable)]
    public async Task BackendDecisionMustBeExplicitAndFresh(HttpStatusCode status,OrganizerDecision expected)
    {
        using var rsa=RSA.Create(2048);
        var factory=new TestFactory(status,rsa);
        var client=new OrganizerAccessClient(Options(rsa),factory);
        Assert.Equal(expected,await client.CheckAsync(Guid.NewGuid(),Guid.NewGuid(),1,default));
        Assert.Equal(expected,await client.CheckAsync(Guid.NewGuid(),Guid.NewGuid(),1,default));
        Assert.Equal(2,factory.Count);
    }

    private static TournamentOrganizerAccessOptions Options(RSA rsa)
    {
        var config=new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>
        {
            ["OrganizerAccess:Enabled"]="true",
            ["OrganizerAccess:AccountConnectUrl"]="https://account.example.test/organizer-access/connect",
            ["OrganizerAccess:AccountCheckUrl"]="https://internal.example.test/internal/organizer-access/check",
            ["Installation:Key"]="room-one",
            ["OrganizerAccess:KeyId"]=Guid.NewGuid().ToString(),
            ["OrganizerAccess:HashKey"]=Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
            ["OrganizerAccess:PrivateKeyPem"]=rsa.ExportPkcs8PrivateKeyPem(),
            ["AccountIdentity:PublicKeyPem"]=rsa.ExportSubjectPublicKeyInfoPem()
        }).Build();
        return new(config,new TestEnvironment());
    }

    private static string Token(RSA rsa,DateTimeOffset now,string purpose,string installation,string access,string audience,string challenge,long generation)
    {
        var header=OrganizerAccessSecurity.Encode(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new {alg="RS256",typ="JWT",kid="account-1"})));
        var payload=OrganizerAccessSecurity.Encode(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new
        {
            iss="pocketrankings-account",sub=Guid.NewGuid().ToString(),aud=audience,name="Fictional Owner",
            purpose,installation,access,state=challenge,generation,iat=now.ToUnixTimeSeconds(),exp=now.AddMinutes(5).ToUnixTimeSeconds(),jti=Guid.NewGuid().ToString()
        })));
        var unsigned=$"{header}.{payload}";
        return unsigned+"."+OrganizerAccessSecurity.Encode(rsa.SignData(Encoding.UTF8.GetBytes(unsigned),HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1));
    }

    private sealed class TestFactory(HttpStatusCode status,RSA rsa):IHttpClientFactory
    {
        public int Count { get; private set; }
        public HttpClient CreateClient(string name) => new(new Handler(this,status,rsa));
        private sealed class Handler(TestFactory factory,HttpStatusCode status,RSA rsa):HttpMessageHandler
        {
            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage message,CancellationToken cancellationToken)
            {
                factory.Count++;
                var request=JsonSerializer.Deserialize<OrganizerAccessRequest>(await message.Content!.ReadAsStringAsync(cancellationToken),
                    new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
                var signature=Convert.FromBase64String(message.Headers.GetValues("X-PR-Organizer-Signature").Single());
                Assert.True(rsa.VerifyData(OrganizerAccessClient.Canonical(request),signature,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1));
                return new(status);
            }
        }
    }

    private sealed class TestEnvironment:IHostEnvironment
    {
        public string EnvironmentName {get;set;}="Production";
        public string ApplicationName {get;set;}="Tests";
        public string ContentRootPath {get;set;}="";
        public IFileProvider ContentRootFileProvider {get;set;}=new NullFileProvider();
    }
}
