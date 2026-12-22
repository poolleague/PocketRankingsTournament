BEGIN;

-- Browser state and the local organizer session are independent from free-player registration.
CREATE TABLE IF NOT EXISTS integ.organizer_access_states (
    state_hash bytea PRIMARY KEY CHECK (octet_length(state_hash)=32),
    created_at timestamptz NOT NULL DEFAULT CURRENT_TIMESTAMP,
    expires_at timestamptz NOT NULL,
    consumed_at timestamptz,
    CHECK (expires_at>created_at),
    CHECK (consumed_at IS NULL OR consumed_at>=created_at)
);

CREATE TABLE IF NOT EXISTS core.organizer_sessions (
    session_hash bytea PRIMARY KEY CHECK (octet_length(session_hash)=32),
    local_account_id bigint NOT NULL REFERENCES core.local_accounts(local_account_id),
    handoff_id uuid NOT NULL,
    account_generation bigint NOT NULL CHECK (account_generation>=1),
    created_at timestamptz NOT NULL DEFAULT CURRENT_TIMESTAMP,
    expires_at timestamptz NOT NULL,
    revoked_at timestamptz,
    CHECK (expires_at>created_at),
    CHECK (revoked_at IS NULL OR revoked_at>=created_at)
);

CREATE INDEX IF NOT EXISTS ix_organizer_access_states_expiry ON integ.organizer_access_states(expires_at);
CREATE INDEX IF NOT EXISTS ix_organizer_sessions_account ON core.organizer_sessions(local_account_id,expires_at) WHERE revoked_at IS NULL;

INSERT INTO core.schema_migrations(migration_name) VALUES ('009_organizer_access') ON CONFLICT DO NOTHING;
COMMIT;
