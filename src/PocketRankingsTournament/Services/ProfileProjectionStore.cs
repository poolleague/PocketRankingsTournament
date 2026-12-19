using System.Diagnostics;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Npgsql;
using PocketRankingsTournament.Models;
using PocketRankingsTournament.Security;

namespace PocketRankingsTournament.Services;

public interface IProfileProjectionStore
{
    Task<IReadOnlyList<TournamentProfileProjectionDelivery>> ClaimDueAsync(int limit, CancellationToken cancellationToken);
    Task RecordAttemptAsync(Guid eventId, bool delivered, int? httpStatus, string? failureCode, int durationMs, CancellationToken cancellationToken);
    Task<TournamentProfileProjectionStatus> GetStatusAsync(CancellationToken cancellationToken);
    Task<int> RequeueNeedsAttentionAsync(string actor, string reason, CancellationToken cancellationToken);
}

// Makes the disabled-by-default Development path explicit without simulating external delivery.
public sealed class DisabledProfileProjectionStore : IProfileProjectionStore
{
    public Task<IReadOnlyList<TournamentProfileProjectionDelivery>> ClaimDueAsync(int limit, CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<TournamentProfileProjectionDelivery>>([]);
    public Task RecordAttemptAsync(Guid eventId, bool delivered, int? httpStatus, string? failureCode, int durationMs, CancellationToken cancellationToken) => Task.CompletedTask;
    public Task<TournamentProfileProjectionStatus> GetStatusAsync(CancellationToken cancellationToken) => Task.FromResult(new TournamentProfileProjectionStatus(0, 0, 0, null));
    public Task<int> RequeueNeedsAttentionAsync(string actor, string reason, CancellationToken cancellationToken) => Task.FromResult(0);
}

// Claims due rows with a short lease so multiple workers cannot deliver the same event concurrently.
public sealed class PostgresProfileProjectionStore(NpgsqlDataSource dataSource, TournamentProfileProjectionOptions options) : IProfileProjectionStore
{
    public async Task<IReadOnlyList<TournamentProfileProjectionDelivery>> ClaimDueAsync(int limit, CancellationToken cancellationToken)
    {
        if (!options.Enabled) return [];
        var rows = new List<TournamentProfileProjectionDelivery>();
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using var command = new NpgsqlCommand("""
            WITH due AS (
              SELECT outbox.projection_event_id FROM integ.profile_projection_outbox outbox
              WHERE outbox.delivery_status='queued' AND outbox.next_attempt_at<=CURRENT_TIMESTAMP
                AND (outbox.locked_until IS NULL OR outbox.locked_until<CURRENT_TIMESTAMP)
              ORDER BY outbox.created_at FOR UPDATE SKIP LOCKED LIMIT @limit
            )
            UPDATE integ.profile_projection_outbox outbox SET locked_until=CURRENT_TIMESTAMP + INTERVAL '5 minutes'
            FROM due, tourn.competitions competition, tourn.participants participant, integ.person_links link
            WHERE outbox.projection_event_id=due.projection_event_id
              AND competition.competition_id=outbox.competition_id
              AND participant.participant_id=outbox.participant_id
              AND link.person_link_id=outbox.person_link_id AND link.link_status='verified'
            RETURNING outbox.projection_event_id,competition.public_uuid,participant.public_uuid,link.person_uuid,
              outbox.occurred_at,outbox.source_revision,outbox.event_name,outbox.discipline,outbox.played_on,
              outbox.placement,outbox.field_size,outbox.matches_won,outbox.matches_lost
            """, connection, transaction);
        command.Parameters.AddWithValue("limit", Math.Clamp(limit, 1, 50));
        await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
            {
                rows.Add(new TournamentProfileProjectionDelivery(
                    reader.GetGuid(0), reader.GetGuid(1), reader.GetGuid(2), reader.GetGuid(3), reader.GetFieldValue<DateTimeOffset>(4),
                    new TournamentProfileResultPayload(reader.GetGuid(1), reader.GetInt32(5), options.SourceLabel, reader.GetString(6), reader.GetString(7), reader.GetFieldValue<DateOnly>(8), reader.GetInt32(9), reader.GetInt32(10), reader.GetInt32(11), reader.GetInt32(12))));
            }
        }
        await transaction.CommitAsync(cancellationToken);
        return rows;
    }

    // Stores only bounded transport metadata and moves exhausted retries to owner-visible attention state.
    public async Task RecordAttemptAsync(Guid eventId, bool delivered, int? httpStatus, string? failureCode, int durationMs, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using var update = new NpgsqlCommand("""
            UPDATE integ.profile_projection_outbox SET
              attempt_count=attempt_count+1,
              delivery_status=CASE WHEN @delivered THEN 'delivered' WHEN attempt_count+1>=12 THEN 'needs_attention' ELSE 'queued' END,
              delivered_at=CASE WHEN @delivered THEN CURRENT_TIMESTAMP ELSE delivered_at END,
              next_attempt_at=CASE WHEN @delivered THEN next_attempt_at ELSE CURRENT_TIMESTAMP + make_interval(secs => LEAST(3600,5*power(2,LEAST(attempt_count,9)))::int) END,
              locked_until=NULL,last_failure_code=CASE WHEN @delivered THEN NULL ELSE @failure END
            WHERE projection_event_id=@event
            RETURNING delivery_status
            """, connection, transaction);
        update.Parameters.AddWithValue("delivered", delivered); update.Parameters.AddWithValue("failure", (object?)failureCode ?? DBNull.Value); update.Parameters.AddWithValue("event", eventId);
        var status = (string?)await update.ExecuteScalarAsync(cancellationToken);
        if (status is not null)
        {
            await using var attempt = new NpgsqlCommand("INSERT INTO integ.profile_projection_delivery_attempts(projection_event_id,outcome,http_status,failure_code,duration_ms) VALUES(@event,@outcome,@status,@failure,@duration)", connection, transaction);
            attempt.Parameters.AddWithValue("event", eventId); attempt.Parameters.AddWithValue("outcome", delivered ? "delivered" : status == "needs_attention" ? "needs_attention" : "retry"); attempt.Parameters.AddWithValue("status", (object?)httpStatus ?? DBNull.Value); attempt.Parameters.AddWithValue("failure", (object?)failureCode ?? DBNull.Value); attempt.Parameters.AddWithValue("duration", Math.Max(0, durationMs));
            await attempt.ExecuteNonQueryAsync(cancellationToken);
        }
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<TournamentProfileProjectionStatus> GetStatusAsync(CancellationToken cancellationToken)
    {
        await using var command = dataSource.CreateCommand("SELECT count(*) FILTER (WHERE delivery_status='queued'),count(*) FILTER (WHERE delivery_status='delivered'),count(*) FILTER (WHERE delivery_status='needs_attention'),min(created_at) FILTER (WHERE delivery_status='queued') FROM integ.profile_projection_outbox");
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        await reader.ReadAsync(cancellationToken);
        return new(
            checked((int)reader.GetInt64(0)),
            checked((int)reader.GetInt64(1)),
            checked((int)reader.GetInt64(2)),
            reader.IsDBNull(3) ? null : reader.GetFieldValue<DateTimeOffset>(3));
    }

    // Requeues only the bounded exception set and writes one product-local audit record with the owner's reason.
    public async Task<int> RequeueNeedsAttentionAsync(string actor, string reason, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(reason)) throw new ArgumentException("A reason is required.", nameof(reason));
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using var update = new NpgsqlCommand("""
            UPDATE integ.profile_projection_outbox SET delivery_status='queued',attempt_count=0,next_attempt_at=CURRENT_TIMESTAMP,locked_until=NULL,last_failure_code=NULL
            WHERE delivery_status='needs_attention' RETURNING projection_event_id
            """, connection, transaction);
        var count = 0;
        Guid target = Guid.Empty;
        await using (var reader = await update.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
            {
                if (count == 0) target = reader.GetGuid(0);
                count++;
            }
        }
        if (count > 0)
        {
            await using var audit = new NpgsqlCommand("INSERT INTO audit.entries(actor_role,actor_display_name,action,target_type,target_uuid,reason,request_id,source,after_json) VALUES('owner',@actor,'profile_projection_requeued','projection_batch',@target,@reason,@request,'ProfileProjectionStore',jsonb_build_object('count',@count))", connection, transaction);
            audit.Parameters.AddWithValue("actor", actor);
            audit.Parameters.AddWithValue("target", target);
            audit.Parameters.AddWithValue("reason", reason.Trim());
            audit.Parameters.AddWithValue("request", Guid.NewGuid().ToString());
            audit.Parameters.AddWithValue("count", count);
            await audit.ExecuteNonQueryAsync(cancellationToken);
        }
        await transaction.CommitAsync(cancellationToken);
        return count;
    }
}

// Delivers fixed-destination signed events asynchronously so Profile outages never block Tournament workflows.
public sealed class ProfileProjectionDeliveryWorker(
    IServiceScopeFactory scopes,
    IHttpClientFactory clients,
    TournamentProfileProjectionOptions options,
    TournamentProfileProjectionSigner signer,
    ILogger<ProfileProjectionDeliveryWorker> logger) : BackgroundService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Enabled) return;
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
        do
        {
            try { await DeliverBatchAsync(stoppingToken); }
            catch (NpgsqlException) when (!stoppingToken.IsCancellationRequested)
            {
                // A transient queue/database failure must never stop the Tournament web host.
                logger.LogWarning("Player Profile projection queue is temporarily unavailable.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    // Keeps every failure category bounded and redacted while preserving automatic retry evidence.
    private async Task DeliverBatchAsync(CancellationToken cancellationToken)
    {
        using var scope = scopes.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<IProfileProjectionStore>();
        foreach (var row in await store.ClaimDueAsync(10, cancellationToken))
        {
            var envelope = new TournamentProfileProjectionEnvelope(row.EventId, "player.result.upsert", 1, "tournament", options.InstallationKey, row.ParticipantId, row.PersonId, row.OccurredAt, row.Payload);
            var body = JsonSerializer.SerializeToUtf8Bytes(envelope, JsonOptions);
            var started = Stopwatch.GetTimestamp();
            var delivered = false; int? status = null; var failure = "transport_failure";
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Post, options.Destination) { Content = new ByteArrayContent(body) };
                request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
                request.Headers.Authorization = new AuthenticationHeaderValue("PR-Event", signer.Sign(row.EventId, body, DateTimeOffset.UtcNow));
                using var response = await clients.CreateClient("PlayerProfileProjection").SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
                status = (int)response.StatusCode;
                if (response.IsSuccessStatusCode)
                {
                    var ack = await response.Content.ReadFromJsonAsync<TournamentProfileProjectionAck>(JsonOptions, cancellationToken);
                    delivered = ack?.EventId == row.EventId && ack.Outcome is "applied" or "staged_unmatched" or "duplicate" or "stale_revision" or "suppressed_privacy";
                    failure = delivered ? "" : "invalid_acknowledgement";
                }
                else failure = "http_failure";
            }
            catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or JsonException)
            {
                logger.LogWarning("Player Profile projection delivery failed with category {Category}.", failure);
            }
            var duration = (int)Math.Min(int.MaxValue, Stopwatch.GetElapsedTime(started).TotalMilliseconds);
            await store.RecordAttemptAsync(row.EventId, delivered, status, delivered ? null : failure, duration, cancellationToken);
        }
    }
}
