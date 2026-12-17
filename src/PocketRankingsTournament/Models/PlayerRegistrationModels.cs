namespace PocketRankingsTournament.Models;

// Carries only the signed Account identity fields Tournament needs to link one local player.
public sealed record TournamentPlayerIdentity(
    Guid PersonId,
    Guid TokenId,
    string DisplayName,
    string InstallationKey,
    DateTimeOffset IssuedAt,
    DateTimeOffset ExpiresAt);

// Returns the raw one-time state only to the initiating browser; storage retains its keyed hash.
public sealed record PlayerRegistrationStartResult(bool Succeeded, string Message, string? State = null);

// Returns the raw local session only once after the identity proof and registration commit atomically.
public sealed record PlayerRegistrationCompleteResult(
    bool Succeeded,
    string Message,
    Guid? PersonId = null,
    string? DisplayName = null,
    string? SessionHandle = null);

// Keeps the player dashboard independent from organizer and bracket mutation models.
public sealed record PlayerRegistrationSummary(
    Guid EventId,
    string EventName,
    Guid CompetitionId,
    string CompetitionName,
    DateTimeOffset StartsAt,
    RegistrationStatus Status);

// Supplies the minimum claims needed to rebuild a locally validated Tournament player principal.
public sealed record TournamentPlayerSessionIdentity(Guid PersonId, string DisplayName);

// Accepts the form-posted proof without ever placing it in a URL or browser storage.
public sealed class PlayerRegistrationCallbackInput
{
    public string Token { get; set; } = "";
    public string State { get; set; } = "";
}
