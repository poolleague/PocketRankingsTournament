# PostgreSQL Database Layout

Version: Player Profile result projection 0.9.0 · updated 2026-12-18

The 0.10.0 hosting-hardening phase does not change the PostgreSQL schema.

Each client installation owns one isolated Tournament database. It shares no
credential, volume, network, or table with League, Account, Player Profile, or
another Tournament client.

| Schema | Responsibility |
|---|---|
| `core` | Installation identity, schema ledger, local accounts, and product-local roles |
| `tourn` | Venues/tables, events, competitions, local participants, entrants, stages, matches, placements, displayed payouts, and temporary live-link hashes |
| `integ` | Optional Account-owned `PersonId` links and one-way-hashed handoff-consumption evidence; no contacts or credentials |
| `audit` | Append-only redacted mutation evidence protected from update/delete by a database trigger |
| `privacy` | Keyed identity suppressions and non-identifying append-only anonymization receipts |

The canonical idempotent contracts are the ordered SQL files under
`src/PocketRankingsTournament/Database/`. Internal
identity columns are database-local `bigint`; public and integration-facing
identifiers are UUIDs. Operational instants use `timestamptz`. A local
participant remains valid without an `integ.person_links` row.

Migration `002_administration_history.sql` adds local administrative accounts,
Owner/Tournament Director/Scorekeeper roles, per-event assignments, consumed
identity-handoff hashes, event-status history, immutable published-draw
revisions, and match-result revisions. `PersonId` appears only in an integration
link; no Tournament table stores a password, contact, subscription charge, or
payment credential.

Migration `003_competition_operations.sql` adds the current draw revision and
publication instant, retained stage revision numbers, stable bracket keys,
seeded/randomized/manual draw strategy, played/forfeit/no-show outcomes, and
venue-table public UUIDs, match scorekeeper assignments, and indexes that
prevent duplicate active display names or bracket identities.
Version 0.4.0 uses the existing match timestamps for ready/called/in-progress
floor state and the existing `payout_displays` table for pre-draw
informational prizes.
Publishing a corrected pre-play draw adds another stage set and snapshot; the
old revision remains in PostgreSQL. Result corrections append another revision
and use `result_version` for optimistic concurrency. Migration
`004_launch_operations.sql` adds constrained `revision_kind` values:
`recorded` for a confirmed score and `downstream_reset` when a
director-confirmed winner reversal invalidates a dependent result. Reset rows
retain prior evidence while current scores, timestamps, and routed entrants
are rebuilt from the corrected path.

Round-robin standings are derived from current completed match revisions. They
are not stored as a second mutable table, which prevents rank data from
drifting from the authoritative scores.

Migration `005_live_tournament_links.sql` adds `tourn.event_live_links`.
Each row retains a public record UUID, owning event, unique 32-byte SHA-256
code hash, non-secret four-character hint, activation/expiry timestamps, and
optional revocation timestamp. A partial unique index permits only one
non-revoked link per event. The usable ten-character code and QR image are
never stored durably or placed in browser storage; a five-minute process-memory
handoff reveals and renders them only on the immediate organizer response.

Published tournaments are completed and then archived rather than deleted.
Draw and result corrections append revisions with actor/reason evidence. There
is no automatic customer-history purge in version 0.6.0. Player opt-out anonymizes
identity without erasing competitive results; subscription cancellation follows the
separate 61-day lifecycle.

`payout_displays` is informational bookkeeping. The foundation does not hold
funds, execute charges, or claim that a displayed amount was paid unless the
operator later records `paid_at` through an approved audited workflow.

Migration `006_player_data_anonymization.sql` removes an opted-out person's Account link, replaces the participant public UUID/name, updates retained entrant labels without changing bracket/result foreign keys, and redacts matching audit identity. Version 0.7.0 extends the receipt with a unique directive token ID so replay is rejected independently from request idempotency; that token ID is not a person identifier. Keyed one-way suppressions and non-identifying receipts remain; no reverse mapping is stored. Subscription cancellation is separate: access disables immediately and platform automation must remove the isolated stack, database, and expired backups after 61 calendar days.

Migration `007_account_player_registration.sql` adds keyed one-time
registration-state hashes, purpose-labeled consumed handoff hashes,
Account-linked competition registrations, and keyed local player-session
hashes. `integ.account_registrations` references the existing verified
`integ.person_links` row and enforces one Account-linked entrant per person and
competition. Anonymization detaches that optional link while retaining the
entrant and results, and deletes its product-local sessions. Raw state, signed
proof, session handle, email, Account cookie, password, and payment data are
never stored.

Migration `008_player_profile_projection.sql` adds a per-result outbox and
bounded delivery-attempt evidence. Each row references a completed competition,
entrant, participant, and still-present verified PersonId link; anonymization
therefore removes undelivered identity-bearing rows by cascade while retaining
competition history. It stores only the versioned result snapshot and delivery
state. Email, credentials, private signing keys, usable proof tokens, response
bodies, and raw provider identifiers are excluded.

## Migration 009 — Organizer access (0.11.0)

`integ.organizer_access_states` stores a keyed 32-byte state hash, created/expiry/consumed timestamps and expiry index. The browser retains a host-only HttpOnly raw secret; a public hashed challenge and signed proof require that secret. `core.organizer_sessions` stores keyed 32-byte session hash, local account FK, nonsecret issuance UUID, Account credential generation, creation/expiry/revocation and active-account expiry index. Sessions expire after eight hours. No signed proof, cookie, email, credentials or payment details are persisted. The transaction reuses local accounts, account person links, roles, consumed handoffs and audit. An advisory lock serializes first-Owner creation; conflicting or historically revoked Owner grants require a separately approved recovery path. Migration is additive and idempotent; rollback retains account/link, replay and revocation evidence and restores a protected verified backup only when necessary.

## 0.12.0 privacy delivery

No new schema objects. Existing migration 006 receipts/suppressions, 007 player registration and 008 projection outbox constraints are reused. A transaction advisory lock serializes registration and anonymity, and duplicate receipt acknowledgement requires matching keyed suppression. Player sessions/outbox cascade on link removal; registration history remains with null link and anonymous label. Preserve organizer accounts and competition records. Replay durable Account privacy directives following backup restore.

## 0.13.0 database security contract

New schema pr_deployment and table pr_deployment.schema_contract (product text primary key, version text required, migrated_at timestamptz required default CURRENT_TIMESTAMP). Introduced in 0.13.0; migration role owns schema/table; application runtime receives USAGE and SELECT only. Product schemas core, tourn, integ, audit, privacy and their existing relations, sequences and routines transfer to pocketrankings_migrator; existing IDs/data and prior documented constraints remain. pocketrankings_runtime receives explicit per-table and column writes described by DatabaseRoleSecurity.cs, schema usage and sequence usage, with no ownership, elevated role attributes, DDL, truncate, or operator-only function access. Bootstrap and deployment roles are scoped to the private PostgreSQL installation. No cross-product database access.

Version 0.13.1 preserves the existing schema and grants. The one-shot migration advances only the release marker in `pr_deployment.schema_contract`; the runtime remains read-only for this contract.
