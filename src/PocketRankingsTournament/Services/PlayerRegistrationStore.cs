using Npgsql;
using PocketRankingsTournament.Models;
using PocketRankingsTournament.Security;

namespace PocketRankingsTournament.Services;

public interface IPlayerRegistrationStore
{
    Task<PlayerRegistrationStartResult> StartAsync(Guid eventId, Guid competitionId, CancellationToken cancellationToken = default);
    Task<PlayerRegistrationCompleteResult> CompleteAsync(TournamentPlayerIdentity identity, string state, CancellationToken cancellationToken = default);
    Task<TournamentPlayerSessionIdentity?> ValidateSessionAsync(string sessionHandle, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PlayerRegistrationSummary>> GetRegistrationsAsync(string sessionHandle, CancellationToken cancellationToken = default);
    Task RevokeSessionAsync(string sessionHandle, CancellationToken cancellationToken = default);
}

// Keeps the Development-only in-memory catalog useful while making unsupported registration fail visibly and safely.
public sealed class DisabledPlayerRegistrationStore : IPlayerRegistrationStore
{
    public Task<PlayerRegistrationStartResult> StartAsync(Guid eventId, Guid competitionId, CancellationToken cancellationToken = default) =>
        Task.FromResult(new PlayerRegistrationStartResult(false, "Player registration is not available in this environment."));
    public Task<PlayerRegistrationCompleteResult> CompleteAsync(TournamentPlayerIdentity identity, string state, CancellationToken cancellationToken = default) =>
        Task.FromResult(new PlayerRegistrationCompleteResult(false, "Player registration is not available in this environment."));
    public Task<TournamentPlayerSessionIdentity?> ValidateSessionAsync(string sessionHandle, CancellationToken cancellationToken = default) => Task.FromResult<TournamentPlayerSessionIdentity?>(null);
    public Task<IReadOnlyList<PlayerRegistrationSummary>> GetRegistrationsAsync(string sessionHandle, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<PlayerRegistrationSummary>>([]);
    public Task RevokeSessionAsync(string sessionHandle, CancellationToken cancellationToken = default) => Task.CompletedTask;
}

// Commits identity linking, entrant creation, replay evidence, audit, and local session as one Tournament transaction.
public sealed class PostgresPlayerRegistrationStore : IPlayerRegistrationStore
{
    private readonly NpgsqlDataSource dataSource;
    private readonly TournamentPlayerAccessSecurity security;
    private readonly TournamentPrivacy privacy;

    public PostgresPlayerRegistrationStore(NpgsqlDataSource dataSource, TournamentPlayerAccessSecurity security, TournamentPrivacy privacy)
    {
        this.dataSource = dataSource;
        this.security = security;
        this.privacy = privacy;
    }

    // Binds a random state to one currently open event and competition without exposing database identifiers.
    public async Task<PlayerRegistrationStartResult> StartAsync(Guid eventId, Guid competitionId, CancellationToken cancellationToken = default)
    {
        var state = security.CreateHandle();
        await using var command = dataSource.CreateCommand("""
            INSERT INTO integ.player_registration_states(state_hash,event_id,competition_id,expires_at)
            SELECT @hash,event_item.event_id,competition.competition_id,CURRENT_TIMESTAMP + INTERVAL '10 minutes'
            FROM tourn.events event_item
            JOIN tourn.competitions competition ON competition.event_id=event_item.event_id
            WHERE event_item.public_uuid=@event AND competition.public_uuid=@competition
              AND event_item.status='registration_open' AND competition.status IN ('draft','registration_open')
              AND competition.current_draw_revision=0
            """);
        command.Parameters.AddWithValue("hash", security.Hash("registration-state", state));
        command.Parameters.AddWithValue("event", eventId);
        command.Parameters.AddWithValue("competition", competitionId);
        return await command.ExecuteNonQueryAsync(cancellationToken) == 1
            ? new PlayerRegistrationStartResult(true, "Continue through Account to register.", state)
            : new PlayerRegistrationStartResult(false, "Registration is not open for that competition.");
    }

    // Consumes both proof and state exactly once before creating or reusing the Account-linked local participant.
    public async Task<PlayerRegistrationCompleteResult> CompleteAsync(TournamentPlayerIdentity identity, string state, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(state)) return new PlayerRegistrationCompleteResult(false, "Registration could not be completed.");
        var sessionHandle = security.CreateHandle();
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        await TournamentPrivacy.LockPlayerAsync(connection,transaction,identity.PersonId,cancellationToken);
        long eventId;
        long competitionId;
        Guid publicEventId;
        await using (var consumeState = new NpgsqlCommand("""
            UPDATE integ.player_registration_states state
            SET consumed_at=CURRENT_TIMESTAMP
            FROM tourn.events event_item,tourn.competitions competition
            WHERE state.state_hash=@state_hash AND state.consumed_at IS NULL AND state.expires_at>CURRENT_TIMESTAMP
              AND event_item.event_id=state.event_id AND competition.competition_id=state.competition_id
              AND competition.event_id=event_item.event_id AND event_item.status='registration_open'
              AND competition.status IN ('draft','registration_open') AND competition.current_draw_revision=0
            RETURNING state.event_id,state.competition_id,event_item.public_uuid
            """, connection, transaction))
        {
            consumeState.Parameters.AddWithValue("state_hash", security.Hash("registration-state", state));
            await using var reader = await consumeState.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                // Npgsql requires the reader to close before the transaction can roll back this neutral failure.
                await reader.DisposeAsync();
                return await RollbackFailureAsync(transaction, "Registration could not be completed.", cancellationToken);
            }
            eventId = reader.GetInt64(0);
            competitionId = reader.GetInt64(1);
            publicEventId = reader.GetGuid(2);
        }

        await using (var tokenReceipt = new NpgsqlCommand("""
            INSERT INTO integ.consumed_identity_handoffs(handoff_hash,expires_at,purpose)
            VALUES(@hash,@expires,'player_registration') ON CONFLICT (handoff_hash) DO NOTHING
            """, connection, transaction))
        {
            tokenReceipt.Parameters.AddWithValue("hash", security.Hash("identity-token", identity.TokenId.ToString("N")));
            tokenReceipt.Parameters.AddWithValue("expires", identity.ExpiresAt);
            if (await tokenReceipt.ExecuteNonQueryAsync(cancellationToken) != 1) return await RollbackFailureAsync(transaction, "Registration could not be completed.", cancellationToken);
        }

        await using (var suppression = new NpgsqlCommand("SELECT 1 FROM privacy.identity_suppressions WHERE suppression_hash=@hash", connection, transaction))
        {
            suppression.Parameters.AddWithValue("hash", privacy.Hash(identity.PersonId));
            if (await suppression.ExecuteScalarAsync(cancellationToken) is not null) return await RollbackFailureAsync(transaction, "This Account cannot be linked to Tournament player data.", cancellationToken);
        }

        long participantId;
        long personLinkId;
        await using (var existing = new NpgsqlCommand("""
            SELECT participant.participant_id,link.person_link_id
            FROM integ.person_links link JOIN tourn.participants participant ON participant.participant_id=link.participant_id
            WHERE link.person_uuid=@person AND link.link_status='verified' AND participant.is_active=true
            FOR UPDATE
            """, connection, transaction))
        {
            existing.Parameters.AddWithValue("person", identity.PersonId);
            await using var reader = await existing.ExecuteReaderAsync(cancellationToken);
            if (await reader.ReadAsync(cancellationToken))
            {
                participantId = reader.GetInt64(0);
                personLinkId = reader.GetInt64(1);
            }
            else
            {
                await reader.DisposeAsync();
                await using var participant = new NpgsqlCommand("INSERT INTO tourn.participants(public_uuid,display_name) VALUES(@uuid,@name) RETURNING participant_id", connection, transaction);
                participant.Parameters.AddWithValue("uuid", Guid.NewGuid());
                participant.Parameters.AddWithValue("name", identity.DisplayName);
                participantId = (long)(await participant.ExecuteScalarAsync(cancellationToken))!;
                await using var link = new NpgsqlCommand("INSERT INTO integ.person_links(participant_id,person_uuid,link_status,verified_at) VALUES(@participant,@person,'verified',CURRENT_TIMESTAMP) RETURNING person_link_id", connection, transaction);
                link.Parameters.AddWithValue("participant", participantId);
                link.Parameters.AddWithValue("person", identity.PersonId);
                personLinkId = (long)(await link.ExecuteScalarAsync(cancellationToken))!;
            }
        }

        var alreadyRegistered = false;
        await using (var existingRegistration = new NpgsqlCommand("SELECT entrant_id FROM integ.account_registrations WHERE competition_id=@competition AND person_link_id=@link", connection, transaction))
        {
            existingRegistration.Parameters.AddWithValue("competition", competitionId);
            existingRegistration.Parameters.AddWithValue("link", personLinkId);
            alreadyRegistered = await existingRegistration.ExecuteScalarAsync(cancellationToken) is not null;
        }
        if (!alreadyRegistered)
        {
            long entrantId;
            await using (var entrant = new NpgsqlCommand("INSERT INTO tourn.entrants(public_uuid,competition_id,display_name,status) VALUES(@uuid,@competition,@name,'registered') RETURNING entrant_id", connection, transaction))
            {
                entrant.Parameters.AddWithValue("uuid", Guid.NewGuid()); entrant.Parameters.AddWithValue("competition", competitionId); entrant.Parameters.AddWithValue("name", identity.DisplayName);
                entrantId = (long)(await entrant.ExecuteScalarAsync(cancellationToken))!;
            }
            await using (var member = new NpgsqlCommand("INSERT INTO tourn.entrant_members(entrant_id,participant_id,member_order) VALUES(@entrant,@participant,1)", connection, transaction))
            { member.Parameters.AddWithValue("entrant", entrantId); member.Parameters.AddWithValue("participant", participantId); await member.ExecuteNonQueryAsync(cancellationToken); }
            await using (var registration = new NpgsqlCommand("INSERT INTO integ.account_registrations(competition_id,entrant_id,person_link_id) VALUES(@competition,@entrant,@link)", connection, transaction))
            { registration.Parameters.AddWithValue("competition", competitionId); registration.Parameters.AddWithValue("entrant", entrantId); registration.Parameters.AddWithValue("link", personLinkId); await registration.ExecuteNonQueryAsync(cancellationToken); }
            await using (var stateChange = new NpgsqlCommand("UPDATE tourn.competitions SET status='registration_open',updated_at=CURRENT_TIMESTAMP WHERE competition_id=@competition AND status='draft'", connection, transaction))
            { stateChange.Parameters.AddWithValue("competition", competitionId); await stateChange.ExecuteNonQueryAsync(cancellationToken); }
        }

        await using (var session = new NpgsqlCommand("INSERT INTO core.player_sessions(session_hash,person_link_id,expires_at) VALUES(@hash,@link,CURRENT_TIMESTAMP + INTERVAL '24 hours')", connection, transaction))
        { session.Parameters.AddWithValue("hash", security.Hash("player-session", sessionHandle)); session.Parameters.AddWithValue("link", personLinkId); await session.ExecuteNonQueryAsync(cancellationToken); }
        await using (var audit = new NpgsqlCommand("""
            INSERT INTO audit.entries(actor_person_uuid,actor_role,action,target_type,target_uuid,reason,request_id,source,after_json)
            VALUES(@person,'player','player_registered','tournament_event',@event,'Account-verified self registration',@request,'PlayerRegistrationStore',jsonb_build_object('registration','account_linked'))
            """, connection, transaction))
        {
            audit.Parameters.AddWithValue("person", identity.PersonId); audit.Parameters.AddWithValue("event", publicEventId);
            audit.Parameters.AddWithValue("request", identity.TokenId.ToString()); await audit.ExecuteNonQueryAsync(cancellationToken);
        }
        await transaction.CommitAsync(cancellationToken);
        return new PlayerRegistrationCompleteResult(true, alreadyRegistered ? "You were already registered." : "Registration complete.", identity.PersonId, identity.DisplayName, sessionHandle);
    }

    // Revalidates every cookie against the product-local session row and active identity link.
    public async Task<TournamentPlayerSessionIdentity?> ValidateSessionAsync(string sessionHandle, CancellationToken cancellationToken = default)
    {
        await using var command = dataSource.CreateCommand("""
            UPDATE core.player_sessions session SET last_activity_at=CURRENT_TIMESTAMP
            FROM integ.person_links link,tourn.participants participant
            WHERE session.session_hash=@hash AND session.revoked_at IS NULL AND session.expires_at>CURRENT_TIMESTAMP
              AND link.person_link_id=session.person_link_id AND link.link_status='verified'
              AND participant.participant_id=link.participant_id AND participant.is_active=true
            RETURNING link.person_uuid,participant.display_name
            """);
        command.Parameters.AddWithValue("hash", security.Hash("player-session", sessionHandle));
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? new TournamentPlayerSessionIdentity(reader.GetGuid(0), reader.GetString(1)) : null;
    }

    // Reads only registrations belonging to the current validated local session.
    public async Task<IReadOnlyList<PlayerRegistrationSummary>> GetRegistrationsAsync(string sessionHandle, CancellationToken cancellationToken = default)
    {
        var rows = new List<PlayerRegistrationSummary>();
        await using var command = dataSource.CreateCommand("""
            SELECT event_item.public_uuid,event_item.name,competition.public_uuid,competition.name,event_item.starts_at,entrant.status
            FROM core.player_sessions session
            JOIN integ.account_registrations registration ON registration.person_link_id=session.person_link_id
            JOIN tourn.entrants entrant ON entrant.entrant_id=registration.entrant_id
            JOIN tourn.competitions competition ON competition.competition_id=registration.competition_id
            JOIN tourn.events event_item ON event_item.event_id=competition.event_id
            WHERE session.session_hash=@hash AND session.revoked_at IS NULL AND session.expires_at>CURRENT_TIMESTAMP
            ORDER BY event_item.starts_at DESC
            """);
        command.Parameters.AddWithValue("hash", security.Hash("player-session", sessionHandle));
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken)) rows.Add(new PlayerRegistrationSummary(reader.GetGuid(0), reader.GetString(1), reader.GetGuid(2), reader.GetString(3), reader.GetFieldValue<DateTimeOffset>(4), Enum.Parse<RegistrationStatus>(string.Concat(reader.GetString(5).Split('_').Select(part => char.ToUpperInvariant(part[0]) + part[1..])), true)));
        return rows;
    }

    // Revokes only the presented local handle; Account credentials and other products remain untouched.
    public async Task RevokeSessionAsync(string sessionHandle, CancellationToken cancellationToken = default)
    {
        await using var command = dataSource.CreateCommand("UPDATE core.player_sessions SET revoked_at=CURRENT_TIMESTAMP WHERE session_hash=@hash AND revoked_at IS NULL");
        command.Parameters.AddWithValue("hash", security.Hash("player-session", sessionHandle));
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task<PlayerRegistrationCompleteResult> RollbackFailureAsync(NpgsqlTransaction transaction, string message, CancellationToken cancellationToken)
    {
        await transaction.RollbackAsync(cancellationToken);
        return new PlayerRegistrationCompleteResult(false, message);
    }
}
