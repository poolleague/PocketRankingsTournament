BEGIN;

CREATE TABLE IF NOT EXISTS integ.player_registration_states (
    state_hash bytea PRIMARY KEY CHECK (octet_length(state_hash) = 32),
    event_id bigint NOT NULL REFERENCES tourn.events(event_id),
    competition_id bigint NOT NULL REFERENCES tourn.competitions(competition_id),
    created_at timestamptz NOT NULL DEFAULT CURRENT_TIMESTAMP,
    expires_at timestamptz NOT NULL,
    consumed_at timestamptz,
    CHECK (expires_at > created_at),
    CHECK (consumed_at IS NULL OR consumed_at >= created_at)
);

ALTER TABLE integ.consumed_identity_handoffs
    ADD COLUMN IF NOT EXISTS purpose text NOT NULL DEFAULT 'organizer_access';

CREATE TABLE IF NOT EXISTS integ.account_registrations (
    account_registration_id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    competition_id bigint NOT NULL REFERENCES tourn.competitions(competition_id),
    entrant_id bigint NOT NULL UNIQUE REFERENCES tourn.entrants(entrant_id),
    person_link_id bigint REFERENCES integ.person_links(person_link_id) ON DELETE SET NULL,
    registered_at timestamptz NOT NULL DEFAULT CURRENT_TIMESTAMP,
    UNIQUE (competition_id, person_link_id)
);

CREATE TABLE IF NOT EXISTS core.player_sessions (
    session_hash bytea PRIMARY KEY CHECK (octet_length(session_hash) = 32),
    person_link_id bigint NOT NULL REFERENCES integ.person_links(person_link_id) ON DELETE CASCADE,
    created_at timestamptz NOT NULL DEFAULT CURRENT_TIMESTAMP,
    last_activity_at timestamptz NOT NULL DEFAULT CURRENT_TIMESTAMP,
    expires_at timestamptz NOT NULL,
    revoked_at timestamptz,
    CHECK (expires_at > created_at)
);

CREATE INDEX IF NOT EXISTS ix_player_registration_states_expiry
    ON integ.player_registration_states(expires_at) WHERE consumed_at IS NULL;
CREATE INDEX IF NOT EXISTS ix_player_sessions_person
    ON core.player_sessions(person_link_id, expires_at) WHERE revoked_at IS NULL;

INSERT INTO core.schema_migrations (migration_name)
VALUES ('007_account_player_registration')
ON CONFLICT (migration_name) DO NOTHING;

COMMIT;
