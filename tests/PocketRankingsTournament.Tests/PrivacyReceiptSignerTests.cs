using System.Security.Cryptography;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using PocketRankingsTournament.Services;

namespace PocketRankingsTournament.Tests;

public sealed class PrivacyReceiptSignerTests
{
    [Fact]
    public void SignsOnlyNonIdentifyingAttemptReceiptAndPrivateHost()
    {
        using var account=RSA.Create(2048);
        using var receiptKey=RSA.Create(2048);
        var config=Configuration(account,receiptKey,"private.example.test");
        using var signer=new PrivacyReceiptSigner(config,new TestEnvironment());
        var request=Guid.NewGuid();var attempt=Guid.NewGuid();
        var receipt=signer.Sign(request,attempt,true,DateTimeOffset.UtcNow);
        Assert.Equal("tournament",receipt.Product);
        Assert.Equal(request,receipt.RequestId);
        Assert.Equal(attempt,receipt.AttemptId);
        Assert.True(receipt.Completed);
        Assert.True(receipt.Duplicate);
        Assert.True(receiptKey.VerifyData(PrivacyReceiptSigner.Canonical(receipt),Convert.FromBase64String(receipt.Signature),HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1));
        Assert.False(signer.AcceptsHost("public.example.test",true));
        Assert.False(signer.AcceptsHost("private.example.test",false));
        Assert.True(signer.AcceptsHost("private.example.test",true));
        Assert.Throws<InvalidOperationException>(()=>signer.Sign(Guid.Empty,attempt,false,DateTimeOffset.UtcNow));
    }

    [Fact]
    public void RejectsReusedSigningKeyAndPublicHostname()
    {
        using var account=RSA.Create(2048);
        using var receiptKey=RSA.Create(2048);
        Assert.Throws<InvalidOperationException>(()=>new PrivacyReceiptSigner(Configuration(account,account,"private.example.test"),new TestEnvironment()));
        Assert.Throws<InvalidOperationException>(()=>new PrivacyReceiptSigner(Configuration(account,receiptKey,"public.example.test"),new TestEnvironment()));
    }

    private static IConfiguration Configuration(RSA account,RSA receipt,string host) =>
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>
        {
            ["PrivacyReceiver:Enabled"]="true",["PrivacyReceiver:PrivateHost"]=host,["PrivacyReceiver:PublicHost"]="public.example.test",
            ["PrivacyReceiver:ReceiptKeyId"]=Guid.NewGuid().ToString(),
            ["PrivacyReceiver:ReceiptPrivateKeyPem"]=receipt.ExportPkcs8PrivateKeyPem(),
            ["AccountIdentity:PublicKeyPem"]=account.ExportSubjectPublicKeyInfoPem(),
            ["Installation:Key"]="fictional-room",["AllowedHosts"]="private.example.test;public.example.test"
        }).Build();

    private sealed class TestEnvironment:IHostEnvironment
    {
        public string EnvironmentName{get;set;}="Production";
        public string ApplicationName{get;set;}="Tests";
        public string ContentRootPath{get;set;}="";
        public IFileProvider ContentRootFileProvider{get;set;}=new NullFileProvider();
    }
}
