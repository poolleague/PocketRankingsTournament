using System.Security.Cryptography;
using System.Text;

namespace PocketRankingsTournament.Services;

// An installation signs non-identifying completion evidence for the exact Account attempt; the private key never leaves the product.
public sealed record PrivacyDeliveryReceipt(string Product, string Installation, Guid RequestId, Guid AttemptId,
    Guid KeyId, bool Completed, bool Duplicate, long IssuedAt, string Signature);

public sealed class PrivacyReceiptSigner : IDisposable
{
    private readonly RSA? key;
    private readonly string installation;
    private readonly Guid keyId;
    private readonly string privateHost;
    private readonly bool development;
    public bool Enabled { get; }

    public PrivacyReceiptSigner(IConfiguration configuration, IHostEnvironment environment)
    {
        Enabled = configuration.GetValue<bool>("PrivacyReceiver:Enabled");
        installation = configuration["Installation:Key"] ?? "";
        privateHost = configuration["PrivacyReceiver:PrivateHost"] ?? "";
        development = environment.IsDevelopment();
        if (!Enabled) return;

        var publicHost = configuration["PrivacyReceiver:PublicHost"] ?? "";
        var allowed = (configuration["AllowedHosts"] ?? "").Split(';', StringSplitOptions.TrimEntries);
        if (!System.Text.RegularExpressions.Regex.IsMatch(installation, "^[a-z0-9](?:[a-z0-9-]{1,98}[a-z0-9])$") ||
            Uri.CheckHostName(privateHost) == UriHostNameType.Unknown || Uri.CheckHostName(publicHost) == UriHostNameType.Unknown ||
            string.Equals(privateHost, publicHost, StringComparison.OrdinalIgnoreCase) ||
            (!development && (!allowed.Contains(privateHost, StringComparer.OrdinalIgnoreCase) || !allowed.Contains(publicHost, StringComparer.OrdinalIgnoreCase))) ||
            !Guid.TryParse(configuration["PrivacyReceiver:ReceiptKeyId"], out keyId) || keyId == Guid.Empty)
            throw new InvalidOperationException("Privacy receiver requires a distinct exact private hostname, public hostname, installation and receipt key ID.");

        ProductionHostingSecurity.RequireRsaKey(configuration, "AccountIdentity:PublicKeyPem", privateKey: false);
        ProductionHostingSecurity.RequireRsaKey(configuration, "PrivacyReceiver:ReceiptPrivateKeyPem", privateKey: true);
        key = RSA.Create();
        key.ImportFromPem(configuration["PrivacyReceiver:ReceiptPrivateKeyPem"]!);
        // A receipt signer must not become an Account identity or another integration signing credential.
        foreach (var setting in new[] { "AccountIdentity:PublicKeyPem", "OrganizerAccess:PrivateKeyPem", "PlayerProfileProjection:PrivateKeyPem" })
        {
            if (configuration[setting] is not { Length: > 0 } otherPem) continue;
            using var other = RSA.Create();
            other.ImportFromPem(otherPem);
            if (key.ExportSubjectPublicKeyInfo().SequenceEqual(other.ExportSubjectPublicKeyInfo()))
                throw new InvalidOperationException("Privacy receipt signing key must be distinct from other product keys.");
        }
    }

    // The ingress and the signature together prevent a browser/public host from invoking the machine route.
    public bool AcceptsHost(string host, bool https) => Enabled && (development || https) &&
        string.Equals(host, privateHost, StringComparison.OrdinalIgnoreCase);

    public PrivacyDeliveryReceipt Sign(Guid requestId, Guid attemptId, bool duplicate, DateTimeOffset now)
    {
        if (key is null || requestId == Guid.Empty || attemptId == Guid.Empty)
            throw new InvalidOperationException("Privacy receipt signer is unavailable.");
        var receipt = new PrivacyDeliveryReceipt("tournament", installation, requestId, attemptId, keyId, true,
            duplicate, now.ToUnixTimeSeconds(), "");
        lock (key)
            return receipt with { Signature = Convert.ToBase64String(key.SignData(Canonical(receipt),
                HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)) };
    }

    public static byte[] Canonical(PrivacyDeliveryReceipt receipt) => Encoding.UTF8.GetBytes(FormattableString.Invariant(
        $"pocketrankings-privacy-receipt-v1\n{receipt.Product}\n{receipt.Installation}\n{receipt.RequestId:D}\n{receipt.AttemptId:D}\n{receipt.KeyId:D}\n{(receipt.Completed ? 1 : 0)}\n{(receipt.Duplicate ? 1 : 0)}\n{receipt.IssuedAt}"));

    public void Dispose() => key?.Dispose();
}
