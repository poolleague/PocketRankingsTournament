# Code Outline

- `Models/TournamentModels.cs` — product vocabulary and public view models.
- `Services/BracketBuilder.cs` — deterministic single/double elimination and
  round-robin topology with balanced seed, bye, and pair rotation handling.
- `Security/TournamentAuthorization.cs` — Tournament-local roles, policies,
  and fail-closed entitlement checks.
- `Security/TournamentPlayerAccess.cs` — installation-bound Account proof
  verification plus purpose-separated keyed state/session hashing.
- `Services/TournamentStore.cs` — PostgreSQL event/lifecycle/audit persistence
  plus the explicitly Development-only fictional store.
- `Services/CompetitionOperationsStore.cs` — competition setup, local entrant
  registration, versioned draw publication, score/result revision, current
  draw rehydration, floor states, payout display, safe winner reversal, and
  bracket advancement for both stores.
- `Services/TournamentCsvExporter.cs` — formula-safe, privacy-bounded entrant,
  result, standings, and audit exports.
- `Services/TournamentReadinessCheck.cs` — database-aware readiness without
  leaking connection details.
- `Services/LiveTournamentLinks.cs` — cryptographic short-code generation,
  one-way hashing, validation, and self-contained local SVG QR rendering.
- `Services/LiveLinkRevealStore.cs` — bounded one-time process-memory handoff
  that keeps a newly issued code out of cookies and durable storage.
- `Services/PostgresSchemaInitializer.cs` — applies the idempotent checked-in
  migrations in filename order when a Tournament database is configured.
- `Services/PlayerRegistrationStore.cs` — atomic Account-linked player
  registration, replay consumption, local session validation, and dashboard
  reads inside the isolated Tournament database.
- `Services/ProfileProjectionStore.cs` — transactional completion outbox,
  bounded delivery attempts, retry leases, and Owner exception requeue.
- `Services/ProductionHostingSecurity.cs` — protected file settings,
  trusted forwarding and encrypted persistent key ring for Production mode.
- `Models/TournamentProfileResultPlacements.cs` — full field placements for
  the projection, including shared places for entrants eliminated in the same round.
- `Security/TournamentProfileProjectionSecurity.cs` — fail-closed projection
  configuration and short-lived body-bound RS256 attempt proofs.
- `Controllers/ProfileProjectionController.cs` — Owner-only delivery status
  and reason-required exception requeue.
- `Controllers/TournamentsController.cs` — public directory, permanent event
  detail, and temporary anonymous live-link resolution.
- `Controllers/OrganizerController.cs` — authenticated event creation,
  lifecycle, competition operations, retained history, and audit views.
- `Controllers/PlayerAccessController.cs` — Account redirect/callback,
  product-local player session, registration dashboard, and logout.
- `Controllers/DevelopmentAccessController.cs` — fictional local role testing;
  every route returns 404 outside Development.
- `Controllers/HelpController.cs` and `Views/Help/` — product-local operating
  guidance that remains available without another platform product.
- `Views/Tournaments/` — event, live-bracket, participant, and payout views.
- `Views/ProfileProjection/` — bounded Owner integration-health controls.
- `Views/Organizer/` — responsive organizer dashboard and workflow.
- `Database/001_initial_schema.sql` — authoritative foundation schema.
- `Database/002_administration_history.sql` — accounts/roles, event
  assignments, replay evidence, lifecycle, draw/result revisions, and enforced
  append-only audit behavior.
- `Database/003_competition_operations.sql` — current draw pointers, retained
  stage revisions, stable bracket keys, draw strategy, result outcome, and
  active-entrant integrity indexes.
- `Database/004_launch_operations.sql` — retained result revision kinds for
  downstream-reset evidence.
- `Database/005_live_tournament_links.sql` — hashed, expiring, revocable
  venue-display locators with one active link per event.
- `Database/006_player_data_anonymization.sql` — keyed opt-out suppression and
  non-identifying anonymization receipts.
- `Database/007_account_player_registration.sql` — one-time registration
  state, proof receipts, Account-linked entrants, and hashed player sessions.
- `.github/workflows/validate.yml` — bounded Release build, test, advisory, and
  isolated Compose validation.
- `docs/AUTHORIZATION_AND_HISTORY.md` — durable role, entitlement, lifecycle,
  retention, correction, privacy, and recovery decisions.
- `docs/THIRD_PARTY.md` — runtime dependency purpose and license inventory.
- `docs/OPERATIONS.md` and `docs/LAUNCH_CHECKLIST.md` — tournament-day operation
  and the exact pre-launch gate.

- Owner sign-in and local sessions: `Controllers/OrganizerAccessController.cs`, `Security/TournamentOrganizerAccess.cs`, `Security/OrganizerCookieValidation.cs`, `Services/OrganizerSessionStore.cs`, `Database/009_organizer_access.sql` and `Views/OrganizerAccess/`.

- Signed privacy acknowledgement: `Services/PrivacyReceiptSigner.cs`, `Controllers/InternalPrivacyController.cs`, existing `PrivacyDirectiveVerifier` and privacy erasure store.

Production database separation: Services/DatabaseRoleSecurity.cs verifies the migration and runtime identities, applies exact grants and publishes the migration-owned schema contract. deployment/postgres/roles.sql and bootstrap.sh run only in the protected one-shot role provisioner; the normal app verifies the contract without startup DDL.
