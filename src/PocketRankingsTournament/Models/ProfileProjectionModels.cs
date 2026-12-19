namespace PocketRankingsTournament.Models;

// Represents the approved versioned boundary without exposing Tournament operational records.
public sealed record TournamentProfileProjectionEnvelope(
    Guid EventId,
    string EventType,
    int SchemaVersion,
    string SourceProduct,
    string TenantKey,
    Guid SourceEntityId,
    Guid PersonId,
    DateTimeOffset OccurredAt,
    TournamentProfileResultPayload Payload);

// Carries only player-level result facts permitted to remain after the source installation is removed.
public sealed record TournamentProfileResultPayload(
    Guid SourceEventId,
    int SourceRevision,
    string SourceLabel,
    string EventName,
    string Discipline,
    DateOnly PlayedOn,
    int Placement,
    int FieldSize,
    int MatchesWon,
    int MatchesLost);

// Keeps the raw PersonId in request memory only; the outbox references the existing integration link.
public sealed record TournamentProfileProjectionDelivery(
    Guid EventId,
    Guid CompetitionId,
    Guid ParticipantId,
    Guid PersonId,
    DateTimeOffset OccurredAt,
    TournamentProfileResultPayload Payload);

public sealed record TournamentProfileProjectionAck(Guid EventId, string Outcome);

public sealed record TournamentProfileProjectionStatus(int Queued, int Delivered, int NeedsAttention, DateTimeOffset? OldestQueuedAt);
