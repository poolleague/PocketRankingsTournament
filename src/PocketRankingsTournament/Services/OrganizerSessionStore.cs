using Npgsql;
using PocketRankingsTournament.Models;
using PocketRankingsTournament.Security;

namespace PocketRankingsTournament.Services;

// Keeps first-Owner creation, consumed browser state, replay evidence, audit and the new session within one isolated transaction.
public sealed class OrganizerSessionStore(NpgsqlDataSource dataSource, OrganizerAccessSecurity security)
{
    public async Task<string> StartAsync(CancellationToken cancellationToken)
    {
        var secret = OrganizerAccessSecurity.NewHandle();
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using (var prune = new NpgsqlCommand("DELETE FROM integ.organizer_access_states WHERE expires_at<CURRENT_TIMESTAMP", connection, transaction))
            await prune.ExecuteNonQueryAsync(cancellationToken);
        await using var command = new NpgsqlCommand("""
            INSERT INTO integ.organizer_access_states(state_hash,expires_at)
            VALUES (@hash,CURRENT_TIMESTAMP+INTERVAL '10 minutes')
            """, connection, transaction);
        command.Parameters.AddWithValue("hash", security.Hash("organizer-state", secret));
        await command.ExecuteNonQueryAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return secret;
    }

    public async Task<string?> CompleteAsync(OrganizerIdentity identity, string browserSecret, CancellationToken cancellationToken)
    {
        if (!OrganizerAccessSecurity.ValidHandle(browserSecret)) return null;
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        // Serializes first-Owner decisions even when two independently valid callbacks reach this installation at once.
        await using (var gate = new NpgsqlCommand("SELECT pg_advisory_xact_lock(923401,1)", connection, transaction))
            await gate.ExecuteNonQueryAsync(cancellationToken);
        await using (var consume = new NpgsqlCommand("""
            UPDATE integ.organizer_access_states SET consumed_at=CURRENT_TIMESTAMP
            WHERE state_hash=@hash AND consumed_at IS NULL AND expires_at>CURRENT_TIMESTAMP
            """, connection, transaction))
        {
            consume.Parameters.AddWithValue("hash", security.Hash("organizer-state", browserSecret));
            if (await consume.ExecuteNonQueryAsync(cancellationToken) != 1) return null;
        }
        long? localAccount = null;
        // Historical Owner grants prevent accidental ownership transfer after revocation.
        await using (var owners = new NpgsqlCommand("""
            SELECT a.local_account_id,r.revoked_at IS NULL AND a.status='active'
                   AND l.revoked_at IS NULL AND l.person_uuid=@person AS matches_owner
            FROM core.account_roles r JOIN core.local_accounts a ON a.local_account_id=r.local_account_id
            LEFT JOIN integ.account_person_links l ON l.local_account_id=a.local_account_id
            WHERE r.role='owner'
            """, connection, transaction))
        {
            owners.Parameters.AddWithValue("person", identity.PersonId);
            await using var reader = await owners.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                if (reader.IsDBNull(1) || !reader.GetBoolean(1) || (localAccount is not null && localAccount != reader.GetInt64(0)))
                    return null;
                localAccount = reader.GetInt64(0);
            }
        }
        if (localAccount is null)
        {
            await using (var link = new NpgsqlCommand("""
                SELECT a.local_account_id,a.status='active' AND l.revoked_at IS NULL
                FROM integ.account_person_links l JOIN core.local_accounts a ON a.local_account_id=l.local_account_id
                WHERE l.person_uuid=@person FOR UPDATE OF a,l
                """, connection, transaction))
            {
                link.Parameters.AddWithValue("person", identity.PersonId);
                await using var reader = await link.ExecuteReaderAsync(cancellationToken);
                if (await reader.ReadAsync(cancellationToken))
                {
                    if (!reader.GetBoolean(1)) return null;
                    localAccount = reader.GetInt64(0);
                }
            }
            if (localAccount is null)
            {
                await using var create = new NpgsqlCommand("""
                    INSERT INTO core.local_accounts(public_uuid,display_name) VALUES (@id,@name) RETURNING local_account_id
                    """, connection, transaction);
                create.Parameters.AddWithValue("id", Guid.NewGuid());
                create.Parameters.AddWithValue("name", identity.DisplayName);
                localAccount = (long)(await create.ExecuteScalarAsync(cancellationToken))!;
                await using var link = new NpgsqlCommand("INSERT INTO integ.account_person_links(local_account_id,person_uuid) VALUES (@id,@person)", connection, transaction);
                link.Parameters.AddWithValue("id", localAccount.Value);
                link.Parameters.AddWithValue("person", identity.PersonId);
                await link.ExecuteNonQueryAsync(cancellationToken);
            }
            await using var grant = new NpgsqlCommand("INSERT INTO core.account_roles(local_account_id,role) VALUES (@id,'owner')", connection, transaction);
            grant.Parameters.AddWithValue("id", localAccount.Value);
            await grant.ExecuteNonQueryAsync(cancellationToken);
        }

        await using (var proof = new NpgsqlCommand("""
            INSERT INTO integ.consumed_identity_handoffs(handoff_hash,local_account_id,expires_at,purpose)
            SELECT @hash,@account,@expires,'organizer_access' WHERE @expires>CURRENT_TIMESTAMP
            ON CONFLICT (handoff_hash) DO NOTHING
            """, connection, transaction))
        {
            proof.Parameters.AddWithValue("hash", security.Hash("organizer-handoff", identity.HandoffId.ToString("D")));
            proof.Parameters.AddWithValue("account", localAccount.Value);
            proof.Parameters.AddWithValue("expires", identity.ExpiresAt.UtcDateTime);
            if (await proof.ExecuteNonQueryAsync(cancellationToken) != 1) return null;
        }
        var handle = OrganizerAccessSecurity.NewHandle();
        await using (var session = new NpgsqlCommand("""
            INSERT INTO core.organizer_sessions(session_hash,local_account_id,handoff_id,account_generation,expires_at)
            VALUES (@hash,@account,@handoff,@generation,CURRENT_TIMESTAMP+INTERVAL '8 hours')
            """, connection, transaction))
        {
            session.Parameters.AddWithValue("hash", security.Hash("organizer-session", handle));
            session.Parameters.AddWithValue("account", localAccount.Value);
            session.Parameters.AddWithValue("handoff", identity.HandoffId);
            session.Parameters.AddWithValue("generation", identity.Generation);
            await session.ExecuteNonQueryAsync(cancellationToken);
        }
        await using (var audit = new NpgsqlCommand("""
            INSERT INTO audit.entries(actor_person_uuid,actor_role,action,target_type,target_uuid,reason,request_id,source)
            SELECT @person,'owner','organizer_sign_in','local_account',public_uuid,'Verified installation Owner handoff',@request,'account'
            FROM core.local_accounts WHERE local_account_id=@account
            """, connection, transaction))
        {
            audit.Parameters.AddWithValue("person", identity.PersonId);
            audit.Parameters.AddWithValue("request", Guid.NewGuid().ToString("D"));
            audit.Parameters.AddWithValue("account", localAccount.Value);
            await audit.ExecuteNonQueryAsync(cancellationToken);
        }
        await transaction.CommitAsync(cancellationToken);
        return handle;
    }

    // Revalidates all local role, account and link state before a remote entitlement is even consulted.
    public async Task<OrganizerSession?> ValidateAsync(string handle, CancellationToken cancellationToken)
    {
        if (!OrganizerAccessSecurity.ValidHandle(handle)) return null;
        await using var command = dataSource.CreateCommand("""
            SELECT l.person_uuid,a.display_name,s.handoff_id,s.account_generation,s.expires_at
            FROM core.organizer_sessions s JOIN core.local_accounts a ON a.local_account_id=s.local_account_id
            JOIN integ.account_person_links l ON l.local_account_id=a.local_account_id
            JOIN core.account_roles r ON r.local_account_id=a.local_account_id AND r.role='owner' AND r.revoked_at IS NULL
            WHERE s.session_hash=@hash AND s.revoked_at IS NULL AND s.expires_at>CURRENT_TIMESTAMP
              AND a.status='active' AND l.revoked_at IS NULL
            """);
        command.Parameters.AddWithValue("hash", security.Hash("organizer-session", handle));
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken)
            ? new(reader.GetGuid(0), reader.GetString(1), reader.GetGuid(2), reader.GetInt64(3), reader.GetFieldValue<DateTimeOffset>(4)) : null;
    }

    public async Task RevokeAsync(string handle, CancellationToken cancellationToken)
    {
        if (!OrganizerAccessSecurity.ValidHandle(handle)) return;
        // Revocation and redacted audit evidence commit together for local logout and denied entitlement decisions.
        await using var command = dataSource.CreateCommand("""
            WITH revoked AS (
                UPDATE core.organizer_sessions SET revoked_at=CURRENT_TIMESTAMP
                WHERE session_hash=@hash AND revoked_at IS NULL RETURNING local_account_id
            )
            INSERT INTO audit.entries(actor_person_uuid,actor_role,action,target_type,target_uuid,reason,request_id,source)
            SELECT l.person_uuid,'owner','organizer_session_revoked','local_account',a.public_uuid,
                'Local session ended or access denied',@request,'organizer_access'
            FROM revoked JOIN core.local_accounts a USING(local_account_id)
            JOIN integ.account_person_links l USING(local_account_id)
            """);
        command.Parameters.AddWithValue("request", Guid.NewGuid().ToString("D"));
        command.Parameters.AddWithValue("hash", security.Hash("organizer-session", handle));
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
