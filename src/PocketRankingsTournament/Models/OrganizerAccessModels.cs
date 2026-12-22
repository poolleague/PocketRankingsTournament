namespace PocketRankingsTournament.Models;

// The proof is installation and browser-bound; only the opaque session handle reaches the encrypted cookie.
public sealed record OrganizerIdentity(Guid PersonId, string DisplayName, Guid HandoffId, long Generation, DateTimeOffset ExpiresAt);
public sealed record OrganizerSession(Guid PersonId, string DisplayName, Guid HandoffId, long Generation, DateTimeOffset ExpiresAt);
public sealed record OrganizerAccessRequest(string Installation, Guid KeyId, Guid PersonId, long Generation, Guid HandoffId, long IssuedAt, Guid Nonce);
