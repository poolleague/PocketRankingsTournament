# Changelog

## 0.12.0 — Unreleased

- Version 0.12.0 adds installation-signed non-identifying privacy receipts, exact private ingress and race-safe suppression against player registration. Retains competition data, removes Account player links and associated outbox/session data, redacts player-bound audit details while preserving organizer identity.
- No new schema objects. Existing migration 006 receipts/suppressions, 007 player registration and 008 projection outbox constraints are reused. A transaction advisory lock serializes registration and anonymity, and duplicate receipt acknowledgement requires matching keyed suppression. Player sessions/outbox cascade on link removal; registration history remains with null link and anonymous label. Preserve organizer accounts and competition records. Replay durable Account privacy directives following backup restore.

## 0.11.0 — Unreleased

- Added disabled-by-default Account-backed Owner sign-in, hashed browser state, revocable local organizer sessions and atomic first-Owner conflict refusal.
- Every protected Owner request validates local role/session and a fresh signed Account decision. Free-player registration and public results remain independent.
- Corrected the PostgreSQL event-start write to UTC, preserved venue timezone, and added stable verified actor identifiers to organizer mutation audits.
- Added migration 009, accessible sign-in/sign-out and payment/support guidance.

## 0.10.0 — Unreleased

- Added fail-closed Production hosting, encrypted persistent session keys,
  explicit trusted proxy/host configuration, mounted secrets and a standalone
  private no-host-port deployment manifest.
- Strengthened database readiness to verify the expected schema and corrected
  missing explicit antiforgery tokens on player registration and sign-out forms.
- No schema changes or live provider, DNS, or Production activation.

## 0.9.0 — Unreleased

- Added a disabled-by-default signed `player.result.upsert` v1 outbox for Account-linked participants when a competition completes.
- Added bounded asynchronous retry evidence plus an Owner-only status and reason-required requeue workflow; Tournament completion remains independent of Player Profile availability.
- Added migration `008_player_profile_projection.sql`, body-bound RS256 proof coverage, and configuration that keeps live delivery fail-closed.
- No League, Production, DNS, live key, provider, tag, or release state changed.

## 0.8.0 — Unreleased

- Added verified Pocket Rankings Account self-registration for open singles competitions without copying email, credentials, Account sessions, or payment data.
- Added an installation-bound five-minute RS256 player proof, keyed one-time registration state, replay receipts, and product-local hashed player sessions.
- Added atomic PersonId linking, participant/entrant creation or reuse, a player registration dashboard, and a public registration call to action while preserving organizer-added walk-ins.
- Added migration `007_account_player_registration.sql`, 69 Release tests, and security-negative coverage for wrong installation, purpose, access, expiry, malformed signed payloads, and tampering.
- Preserved the existing player anonymization guarantee: Account-linked registrations detach from the removed identity link while product-local sessions are deleted and competitive results remain.
- Proved migration idempotency and real PostgreSQL registration/replay behavior in a disposable isolated stack; no DNS, real email, payment provider, Sandbox, or Production activation occurred.

## 0.7.0 — Unreleased

- Added a disabled-by-default internal receiver for Account-signed player anonymization directives.
- Enforced RS256 signature, key ID, issuer, Tournament audience, purpose, installation, issuance, two-minute expiry, and unique token ID before exposing identity to the anonymization store.
- Added replay-resistant receipt schema and security-negative verification tests.
- Kept live Account dispatch, acknowledgements, League changes, DNS, deployment, tags, and releases out of scope.

## 0.6.0 — Unreleased

- Added transactional anonymization of Account-linked participants while preserving historical brackets, results, standings, placements, and payouts.
- Added random installation-local deleted-player labels, replacement public participant UUIDs, removal of Account links, and redaction of matching audit identity.
- Added keyed one-way future-link suppressions and non-identifying append-only request receipts.
- Added migration `006_player_data_anonymization.sql`, focused tests, configuration, and lifecycle/restore documentation.
- Live signed Account delivery, acknowledgements, League changes, DNS, deployment, tags, and releases remain excluded.

## 0.5.0 — Unreleased

- Added auditable temporary Live Tournament Links with cryptographically random
  ten-character addresses, one-way SHA-256 storage, bounded expiry, rotation,
  manual revocation, and automatic archival revocation.
- Added anonymous read-only `/live/{code}` tournament views without changing
  permanent visibility or directory discovery.
- Added one-time organizer copy controls and self-contained local SVG QR codes;
  no external QR service receives a Tournament address.
- Added migration `005_live_tournament_links.sql`, focused lifecycle/security
  tests, and synchronized Help, operations, schema, deployment, and launch
  documentation.
- League, Account, DNS, Sandbox, Production, secrets, tags, and releases remain
  unchanged.

## 0.4.0 — Unreleased

- Added single-cycle round-robin scheduling for even and odd fields with live,
  deterministic standings and CSV export.
- Added ready/called/in-progress floor controls, assigned-table requirements,
  and prevention of concurrent active matches on one physical table.
- Corrected larger-field double-elimination loser routing, propagated odd-field
  byes through resolved paths, and activated the if-needed final only when the
  elimination-side finalist wins the first championship match.
- Added director-confirmed winner reversals that reset only dependent later
  matches, retain superseded result versions, and invalidate stale score forms.
- Added private/unlisted/public visibility controls, informational payout
  administration, printable public views, formula-safe entrant/result/
  standings/audit CSV exports, and an in-product tournament-day Help guide.
- Added fail-closed Production database configuration, database-aware readiness,
  process liveness, loopback-only Compose publishing, service restart policies,
  and a bounded GitHub validation workflow.
- Added migration `004_launch_operations.sql` to distinguish retained
  downstream-reset revisions from confirmed result revisions.
- DNS, external Account integration, live payments, Sandbox, Production,
  release tags, and GitHub Releases remain unchanged.

## 0.3.0 — Unreleased

- Added organizer competition setup for pool discipline, entrant type,
  single/double-elimination format, race lengths, handicap use, rules, and an
  optional double-elimination final reset.
- Added local registration, waitlist/check-in/withdrawal status, venue-table
  inventory and assignment, plus seeded, randomized, and manual draw
  publication with immutable revision snapshots.
- Added score, forfeit, and no-show recording with optimistic versions,
  append-only result corrections, and transactional bracket advancement.
- Added exact per-event authorization for delegated roles and per-match scope
  for scorekeepers; only fictional Development identities may use local
  all-event/all-match assignments.
- Added additive PostgreSQL migration `003_competition_operations.sql`,
  organizer/mobile UI, and focused operational/schema/security tests.
- Refreshed the test runner and coverage packages after the advisory scan found
  legacy vulnerable transitive libraries; the final graph reports none.
- DNS, external Account integration, subscriptions, payments, Sandbox, and
  Production deployment remain deliberately unchanged.

## 0.2.0 — Unreleased

- Added Tournament-local Owner, Tournament Director, and Scorekeeper policies,
  fail-closed entitlement checks, and fictional Development-only access.
- Added private event creation, one-way lifecycle controls, retained history,
  append-only audit evidence, and the administration/history schema.

## 0.1.0 — Unreleased

- Established the owner-approved Tournament and shared-platform working rules.
- Added an ASP.NET Core MVC/.NET 8 application and isolated PostgreSQL/Docker
  foundation.
- Added a responsive Pocket Rankings tournament directory and live bracket
  experience using fictional data.
- Added pool-first discipline, entrant, race, handicap, stage, table, result,
  placement, payout-display, identity-link, and audit vocabulary.
- Added deterministic single- and double-elimination bracket topology with
  balanced seeding, byes, loser routing, and an optional final reset.
- Documented competitive reconnaissance and the amateur/community product
  direction. No payments, external delivery, Account token consumption,
  cross-product transport, DNS, or deployment is included.

## 0.13.0

- Separate one-shot database bootstrap/ownership and schema migration from the normal application runtime. Add migration-owned release marker, deny privileged runtime connections and enforce explicit grants.

## 0.13.1

- Upgrade application and test projects, Linux SDK/runtime images and CI to .NET 10 LTS. Pin the 10.0 SDK feature line; replace deprecated trusted-network and PKCS#12 certificate-loading APIs. Preserve product data and encrypted session-key compatibility.
