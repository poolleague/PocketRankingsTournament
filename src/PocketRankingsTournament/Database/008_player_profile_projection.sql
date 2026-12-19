BEGIN;

CREATE TABLE IF NOT EXISTS integ.profile_projection_outbox (
    projection_event_id uuid PRIMARY KEY,
    competition_id bigint NOT NULL REFERENCES tourn.competitions(competition_id),
    entrant_id bigint NOT NULL REFERENCES tourn.entrants(entrant_id),
    participant_id bigint NOT NULL REFERENCES tourn.participants(participant_id),
    person_link_id bigint NOT NULL REFERENCES integ.person_links(person_link_id) ON DELETE CASCADE,
    source_revision integer NOT NULL DEFAULT 1 CHECK (source_revision > 0),
    event_name varchar(160) NOT NULL,
    discipline varchar(40) NOT NULL,
    played_on date NOT NULL,
    placement integer NOT NULL CHECK (placement > 0),
    field_size integer NOT NULL CHECK (field_size >= placement),
    matches_won integer NOT NULL CHECK (matches_won >= 0),
    matches_lost integer NOT NULL CHECK (matches_lost >= 0),
    occurred_at timestamptz NOT NULL,
    delivery_status varchar(24) NOT NULL DEFAULT 'queued'
        CHECK (delivery_status IN ('queued','delivered','needs_attention')),
    attempt_count integer NOT NULL DEFAULT 0 CHECK (attempt_count >= 0),
    next_attempt_at timestamptz NOT NULL DEFAULT CURRENT_TIMESTAMP,
    locked_until timestamptz,
    delivered_at timestamptz,
    last_failure_code varchar(80),
    created_at timestamptz NOT NULL DEFAULT CURRENT_TIMESTAMP,
    UNIQUE (competition_id, participant_id, source_revision)
);

CREATE TABLE IF NOT EXISTS integ.profile_projection_delivery_attempts (
    attempt_id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    projection_event_id uuid NOT NULL REFERENCES integ.profile_projection_outbox(projection_event_id) ON DELETE CASCADE,
    attempted_at timestamptz NOT NULL DEFAULT CURRENT_TIMESTAMP,
    outcome varchar(24) NOT NULL CHECK (outcome IN ('delivered','retry','needs_attention')),
    http_status integer CHECK (http_status BETWEEN 100 AND 599),
    failure_code varchar(80),
    duration_ms integer NOT NULL CHECK (duration_ms >= 0)
);

CREATE INDEX IF NOT EXISTS ix_profile_projection_due
    ON integ.profile_projection_outbox(next_attempt_at, created_at)
    WHERE delivery_status='queued';
CREATE INDEX IF NOT EXISTS ix_profile_projection_attention
    ON integ.profile_projection_outbox(created_at)
    WHERE delivery_status='needs_attention';
CREATE INDEX IF NOT EXISTS ix_profile_projection_attempt_event
    ON integ.profile_projection_delivery_attempts(projection_event_id, attempted_at DESC);

INSERT INTO core.schema_migrations (migration_name)
VALUES ('008_player_profile_projection')
ON CONFLICT (migration_name) DO NOTHING;

COMMIT;
