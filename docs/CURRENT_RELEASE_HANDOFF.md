# Current Release Handoff

Last verified: 2026-12-23 (America/New_York)

## Active foundation

- Repository: `poolleague/PocketRankingsTournament`
- Branch: `codex/dotnet10-upgrade` (stacked on `codex/postgres-least-privilege`)
- Competition-operations phase baseline: `e5907b8`
- Launch-readiness phase baseline: `13a42d0`
- Live-link phase baseline: `c722300`
- Owner approved the shared Platform rules and the initial Tournament
  foundation on 2026-09-13.
- Owner approved the Tournament-only administration/history phase on
  2026-09-13 and explicitly prohibited changes to PoolLeagueWeb or other
  product repositories.
- League is being changed separately by Claude. This repository must not
  modify, switch, clean, or depend on that workspace.

## Approved runtime/schema phase

- ASP.NET Core MVC on .NET 10 LTS, PostgreSQL, Docker, and an isolated Compose
  project/network.
- Core event, local participant, optional PersonId-link, registration, bracket,
  match/result, placement, displayed-payout, and append-only audit data.
- Public tournament list/detail, responsive live bracket, results, placements,
  and payout views.
- Extensible discipline and stage vocabulary; single elimination, double
  elimination, and round robin are implemented engines.
- Deterministic fictional development data and no real external delivery.
- Tournament-local Owner, Tournament Director, and Scorekeeper policies;
  responsive organizer dashboard; private draft creation; one-way lifecycle;
  completed/archived history; and append-only audit evidence.
- PostgreSQL-backed event creation and lifecycle/audit reads and writes, with a
  fictional in-memory store only when no connection exists in Development.
- Additive administration/history schema covering local accounts/roles,
  per-event assignments, consumed handoffs, status history, draw revisions,
  result revisions, and database-enforced audit immutability.
- Player-only Account token consumption is implemented and disabled by default.
  Organizer Account access, invitations, live cross-product transport, real
  payments, DNS, SB, and Production remain deferred and require their own
  approvals. Production administration fails closed meanwhile.
- Owner approved the Tournament-only competition-operations phase on
  2026-09-13, including commit/push, while confirming Tournament DNS has not
  been updated and must remain out of scope.
- Competition setup, local registration/waitlist/check-in/withdrawal state,
  venue table inventory/assignment, seeded/randomized/manual draw publication,
  score/forfeit/no-show recording, optimistic result versions, and winner/loser
  bracket advancement are implemented for single- and double-elimination.
  Later scheduling engines remain explicit roadmap work.
- Delegated Tournament Director and Scorekeeper access now requires an exact
  event assignment; scorekeepers additionally require a stable match-key
  assignment. Only marked fictional Development identities accept local
  all-event/all-match assignments.
- Additive migration `003_competition_operations.sql` retains draw-stage
  revisions and adds current-draw, bracket-key, strategy, outcome, and entrant
  integrity contracts.
- On 2026-09-14 the owner directed continued Tournament coding toward a usable
  launch candidate and required complete relevant repository documentation.
  The owner again explicitly prohibited any operation in PoolLeagueWeb because
  Claude is actively building League.
- Version 0.4.0 adds single-cycle round robin, derived standings, match floor
  states and table-conflict checks, corrected larger double-elimination routes,
  odd-field bye propagation, conditional-final activation, director-confirmed
  downstream result reset, informational payout management, visibility,
  printing, safe CSV exports, Help, readiness/liveness, and CI validation.
- Additive migration `004_launch_operations.sql` labels confirmed versus
  downstream-reset result revisions. No League, Account, DNS, Sandbox,
  Production, secret, tag, or release state changed.
- On 2026-09-14 the owner approved the Tournament-only Live Tournament Link
  phase: temporary anonymous display addresses, one-time copy/QR reveal,
  expiration, rotation, revocation, archival shutdown, migration, tests,
  documentation, commit, and push. League, DNS, and deployment remain excluded.
- Version 0.5.0 adds `/live/{code}` read-only event views backed by random
  ten-character codes whose SHA-256 hashes alone are retained. Owners and
  assigned Tournament Directors may activate 1–168 hour links after
  registration opens. Rotation and manual revocation are audited; archival
  revokes the active link in the lifecycle transaction. QR SVG is generated
  locally without disclosing the address to a third-party service.
- Additive migration `005_live_tournament_links.sql` retains safe link metadata
  and enforces unique hashes plus one non-revoked link per event.
- Version 0.6.0 adds Account-directed, transactionally idempotent participant anonymization. Brackets and results remain intact under random installation-local deleted-player identities; Account links and reverse mappings are removed. Migration `006_player_data_anonymization.sql` adds keyed suppressions and non-identifying receipts.
- Version 0.7.0 adds the disabled-by-default signed receiver, exact audience/installation/time verification, and unique token receipts. Live Account dispatch, acknowledgement persistence, retries, alerts, and explicit activation remain deferred.
- Version 0.8.0 adds Account-verified self-registration for open competitions,
  installation-bound five-minute player proofs, keyed one-time state and replay
  receipts, PersonId-linked local participants, hashed local sessions, a player
  registration dashboard, and migration `007_account_player_registration.sql`.
  This flow is distinct from organizer entitlement and copies no contact,
  credential, Account session, or payment data.
- Version 0.9.0 adds a disabled-by-default `player.result.upsert` v1 outbox for
  Account-linked participants when a competition completes. It uses
  short-lived body-bound RS256 proofs, asynchronous bounded retry, and
  Owner-only status/requeue controls. Walk-ins are excluded, completion does
  not depend on Player Profile availability, and no contact or detailed
  bracket/score-sheet data is projected.
- Version 0.10.0 adds fail-closed Production-mode hosting, mounted secrets,
  independently encrypted persistent session keys, exact proxy/host trust,
  isolated no-host-port Production Compose and schema-aware readiness.
  Player registration and sign-out forms now explicitly emit CSRF tokens.
  No schema changes, organizer handoff, or live activation.

## Current validation

- Release build: PASS, zero warnings/errors.
- Focused automated tests: PASS, 88/88.
- Version 0.10.0 Production-mode local fixture: trusted-proxy HTTPS, HSTS,
  no app/database host ports, non-root app, encrypted persistent XML key
  ring, untrusted forwarded HTTPS and unknown host both refused. The
  normal public registration form accepted a verified Account proof;
  missing CSRF and organizer access using a player session were refused.
  The authenticated player session and data survived app recreation.
- Isolated PostgreSQL stop produced liveness 200 and readiness 503,
  with readiness recovered after restart. Mode-0600 backup restored
  500 outbox rows from two fixture runs and migration ledger entries 002–008.
- Final mobile Lighthouse at 390×844 on the Tournament directory scored 100
  across Performance, Accessibility, Best Practices and SEO. Corrected
  the missing page description from the previous candidate.
- Validated local application image ID: `sha256:7cb7c2d9cb4a68b61ae5bf74866ed1846e155193c8838057fe9a4a47fa21bdfd`.
- The final 0.10.0 private TLS worker delivered all 250 events in 125.8
  seconds with no failures or duplicate consumer results. Max sampled Tournament
  readiness 10 ms, Account readiness 65 ms, Profile directory 23 ms.
  These fixture measurements do not certify the live host.
- Version 0.9.0 isolated PostgreSQL 17 validation: all eight migration
  scripts applied and reapplied, ledger entries 002–008 retained. Owner
  completion queued three Account-linked finishers (including an eliminated
  player) and excluded one walk-in. The worker delivered all three across
  product-private networks via a temporary app-only egress route. Owner
  requeue retained the reason and the retry did not duplicate the result.
  Scorekeeper access and missing CSRF were refused.
- Final bounded 250-event run: 250 delivered, 250 applied, 250 retained
  results, zero failed, 125.7 seconds elapsed. Maximum sampled Tournament
  database-readiness response was 5 ms and Profile directory response 85 ms.
  Protected custom-format backup (mode 0600) restored successfully to a
  disposable PostgreSQL database. No Production activation was performed.
- Local Owner integration UI renders at desktop and fits a 390px phone
  viewport without horizontal document overflow. Final public Tournament
  Lighthouse: 100 Performance, 100 Accessibility, 100 Best Practices,
  90 SEO (missing page meta description is advisory).
- Version 0.5.0 browser: activation reveals one copyable address and local QR,
  refresh removes the full code, anonymous viewing after sign-out PASS, 390px
  live/organizer layouts fit without document overflow, manual deactivation
  records audit evidence, and the revoked and malformed addresses return 404.
  Browser console errors are empty.
- Docker Compose configuration: PASS with a local placeholder supplied only to
  the validation process.
- Browser: public directory and bracket render; no browser console errors;
  390px layout has no horizontal document overflow; phone menu opens and closes.
- Local administration runtime: anonymous redirect PASS; Owner create and full
  draft-to-archive history PASS; Scorekeeper create denial PASS; retained five
  status transitions and five matching audit entries PASS.
- Security runtime: missing-CSRF mutation rejected with 400; private draft UUID
  returned 404 publicly; CSP, no-referrer, no-sniff, and organizer no-store
  response headers present.
- 390px Development role-selection and organizer dashboard layouts: PASS by
  rendered browser inspection; organizer document width remains within the
  viewport and the browser console has no errors.
- PostgreSQL 17 container/schema execution: PASS through all seven migrations;
  app restart reapplied the idempotent contracts and retained the database.
- Player registration runtime: PASS with fictional identities and a memory-only
  RSA key. The first proof returned 302 and atomically created one registration,
  hashed session, proof receipt, audit entry, and consumed state; identical
  replay returned the neutral problem view and did not add a registration.
- Competition operations: automated create/register/publish/result/advance,
  stale-version refusal, correction boundary, registration lock, check-in field
  filtering, table assignment, completion prerequisites, and exact event/match
  assignment checks PASS.
- Updated organizer browser: competition setup, four-entrant registration,
  draw publication, table inventory, score/table controls, audit evidence, and
  corrected draw-version label PASS. The 390x844 organizer view has no
  horizontal document overflow (`390` viewport / `375` document), and the
  browser console reports no errors.
- Version 0.4.0 browser: Help and navigation render; organizer exports,
  informational payouts, floor controls, visibility, and downstream-reset
  confirmation are present; public Print renders; browser console errors are
  empty. `/health/live`, `/health/ready`, and `/health` return bounded healthy
  Tournament JSON in Development, and a Production process without PostgreSQL
  fails immediately.
- Automated complete-field simulation passes for 3/4/5/8-player double
  elimination and even/odd round robin pair coverage. Database-readiness
  failure, protected backup/restore, the new player-registration phone/browser
  matrix, accessibility inspection, and bounded load evidence remain required by
  `LAUNCH_CHECKLIST.md` before deployment review.

## Product intent

Serve amateur leagues, rooms, bars, clubs, fundraisers, and community events.
Keep the Pocket Rankings family resemblance while optimizing Tournament for
venue operations and player phone use. See `COMPETITIVE_RECON.md`.

## 0.11.0 Tournament Owner access

Owner handoff, atomic local binding, hashed browser state/session, live private signed authorization, payment/support guidance, local sign-out and migration 009 are implemented. Free-player registration remains separate. The initial workflow exposed a PostgreSQL UTC-only timestamp requirement; event creation now writes UTC and retains the venue timezone. The remote Sandbox and public launch gates remain open.

Verified 2026-12-22 in a disposable local Production-mode HTTPS fixture:

- Account Release tests 48/48 and Tournament 100/100, no known vulnerable packages from the configured NuGet sources.
- Valid Owner sign-in, wrong browser/owner denial, concurrent callback replay (exactly one accepted), anonymous access and missing CSRF refusal, conflicting first Owner, local logout and expiry.
- The private endpoint is unavailable from public ingress. Current entitlement, cancellation, key revocation and Account credential-generation changes deny immediately; Account outage blocks organizer actions while public pages remain available. Recreated apps retained valid local sessions and schema.
- Actual Owner creates a private event and competition, opens registration, free player registers independently, and player cannot read or mutate organizer operations. Local role revocation refuses subsequent handoff.
- Browser workflows at 1440x900, 390x844 and 844x390 had no document overflow or page-script error; mobile checkbox menu is keyboard-operable, and actual browser player registration works.
- Mobile Lighthouse on Organizer sign-in and authenticated dashboard scored 100 in Performance, Accessibility, Best Practices, SEO and Agentic Browsing. Authenticated back/forward cache was unavailable on the protected no-store screen. The public report was valid and complete despite a Windows Chrome launcher temporary-folder cleanup error.
- Fifty authenticated live access checks after recreation: median 12.6 ms, maximum 38.5 ms, all successful. This is a bounded local observation, not remote capacity certification.
- Protected custom-format mode-0600 backup restoration matched the source inventory. No public app/database ports; only the disposable loopback TLS proxy was published. No sensitive/unhandled diagnostic markers detected. All fixture resources and temporary keys removed. Remote Sandbox, production keys, public routing, real email and Stripe remain unactivated.

Tournament 0.11.0 final local image: `sha256:c143ad95a5e5387733d47edafffea480272e4a749af3124fc4c3ca115104f9b2`. Backup restored eight numbered migration-ledger entries (002–009), one Owner grant, 12 organizer session rows, one event, and one Account registration.

## 0.12.0 privacy delivery candidate

Version 0.12.0 adds installation-signed non-identifying privacy receipts, exact private ingress and race-safe suppression against player registration. Retains competition data, removes Account player links and associated outbox/session data, redacts player-bound audit details while preserving organizer identity.

No new schema objects. Existing migration 006 receipts/suppressions, 007 player registration and 008 projection outbox constraints are reused. A transaction advisory lock serializes registration and anonymity, and duplicate receipt acknowledgement requires matching keyed suppression. Player sessions/outbox cascade on link removal; registration history remains with null link and anonymous label. Preserve organizer accounts and competition records. Replay durable Account privacy directives following backup restore.

Private Sandbox, public DNS, real email/payment and Production activation remain separately approved.

Verified 2026-12-22 in disposable Production-mode PostgreSQL/TLS fixtures for Account, one Player Profile and two independent Tournament installations.

- Release suite totals: Account 55/55, Player Profile 50/50, Tournament 102/102. NuGet advisory scans reported no known vulnerable packages from configured sources.
- Actual Account irreversible opt-out with current-password verification and CSRF; concurrent first submissions produced one request. Both separate Tournament registrations and Profile session/aggregate were created through real handoff flows. Erasure removed player links, sessions, aggregates, inbox source identifiers and queued result projections while retaining event/entrant records, anonymized label and independent organizer identity.
- One Tournament receiver was unavailable; the other two acknowledged before it recovered and retried. Invalid receipt key failed closed into Needs attention; controlled retry accepted a fresh signed duplicate. Private direct wrong-purpose/installation returned 401, conflicting request/person 409, valid duplicate 200. A signed future result was refused as suppressed_privacy. New player-only Account handoffs stopped immediately after opt-out.
- Recreated the application after an expired lease; a new fenced attempt recovered. The eighth failed attempt moved to Needs attention and audited operator requeue recovered it. New destination discovery materialized all known requests; an unconfigured third Tournament stayed pending and private status reported HTTP 503. League stayed pending throughout.
- Restored mode-0600 pre-erasure backups of Player Profile and one Tournament, then replayed durable completed Account directives before reopening the fixture. Suppression and non-identifying receipts were recreated.
- Bounded actual worker load: 20 requests, 60 matching signed acknowledgements, zero load failures, 40.4 seconds. Maximum sampled readiness: Account 32.8 ms, Profile 28.3 ms, Tournament installations 25.4 and 19.8 ms. Local observation only.
- Authenticated Account consent and status were checked at 1440x900, 390x844 and 844x390, including keyboard confirmation, wrong-password refusal and no document overflow/script errors. Both mobile Lighthouse audits scored Performance 100, Accessibility 100, Best Practices 100, Agentic Browsing 100, SEO 90 (missing meta description on private page). Back/forward cache is unavailable on authenticated no-store pages.
- Final protected restore matched all four database inventories. Account retained 24 fictional requests, 96 installation targets, 82 attempt rows and three destinations. Each consumer retained 24 suppressions/receipts; Profile retained zero profiles; each Tournament retained its original event and zero person links. Final private aggregate: 72 acknowledged, 24 unconfigured pending, 24 League pending; no in-flight or needs-attention targets. No app/database host port or detected sensitive/unhandled diagnostic markers. Disposable stacks, backups, networks and keys removed.

Final validated local tournament image: `sha256:037bc3fec371a115875ca2f02fc6392f6f4ba4775c0a39026b38bfad440a753e`.

## 0.13.0 PostgreSQL role separation

The standalone deployment now uses the original product-local bootstrap database identity only in a protected one-shot role provisioner. It transfers existing known schemas and objects to the non-superuser migration owner, then the one-shot exact application image applies idempotent schema and grants. The normal app uses an independent non-owner, non-superuser runtime role and refuses incorrect roles, DDL-capable access or a missing release marker before hosting requests. Development retains its local bootstrap workflow. The dedicated migration connection file never enters the normal app.

The new pr_deployment.schema_contract table is migration-owned and runtime-readable only. Existing domain rows, IDs, privacy receipts and audit evidence are preserved. Runtime receives bounded product-specific write permissions, sequence usage and no DDL or truncate permission. Grant changes are repeated from the exact source on migration; direct operator-only functions remain inaccessible. Prepare protected backups and quiesce the app before any upgrade or rollback.

### Local acceptance

- Release tests 106/106; dependency advisory scan found no known vulnerable NuGet packages from configured sources. Production Compose validation and independent image build passed.
- Three predecessor products started with their original product-local database owner. Actual fictional Account signup and ready listing, Owner-created Tournament event, and Profile identity handoff/session were present before the protected upgrade. Each mode-0600 pre-migration dump restored separately. Explicit ownership transfer and role/migration one-shot services completed before opening the restricted app.
- Normal runtime identities denied CREATE SCHEMA, CREATE TEMP TABLE, ALTER, DROP, TRUNCATE, CREATE ROLE, SET ROLE migration owner and release-marker mutation. Each app refused a privileged legacy database connection. Operator privacy requeue, protected audit/receipt changes and direct catalog lifecycle edit were denied. Runtime cannot CONNECT to maintenance or separately restored databases.
- Verified actual Account signup and listing update, verified Owner session and Tournament event/competition/table/visibility/lifecycle updates, free-player phone registration, Profile session reuse, signed privacy erasure, two receiver acknowledgements and retained anonymous tournament history with the new roles. No fictional contact data was sent externally. Restored post-change dumps matched representative pre/post inventories and the release marker; migrations and roles reapplied idempotently.
- Four-product responsive checks passed 1440x900, 390x844 and 844x390. Local capped catalog test (60 requests, concurrency six) passed all responses: at the 192/160 MiB app/DB caps median 99 ms, p95 202 ms, max 655 ms; at smaller 160/128 MiB caps median 101 ms, p95 693 ms, max 885 ms. The second profile is the proposed shared-droplet reserve profile. Results are fictional local observations.
- Existing PostgreSQL maintenance databases are default-deny for runtime. Any later separately restored database in the same isolated cluster must revoke runtime/public CONNECT before the normal service starts. Recovery stacks remain private and applicable durable privacy directives must be replayed before reopening.

Final candidate local image manifest sha256:6ca525197b12ad67207db6488e8c5264f8375e266d70018ffadf0be29178f8b5.

### Private remote Sandbox certification (2026-12-22/23)

The four-product private Sandbox used this exact runtime candidate (d2175d4) and the independent Website candidate, separate product PostgreSQL volumes, dedicated internal app ingress, exact temporary TLS and a separate loopback-only proxy. All role preparation/migration one-shot exits were zero after correcting the TCP readiness race. Fresh protected application/database credentials were separated. Account signup/catalog, first Organizer handoff, event/competition/table/lifecycle changes, Profile identity handoff, mobile player registration, signed privacy erasure and both receiver receipts passed. Public internal-path requests returned 404. Runtime identities were denied schema/role/marker/truncate operations and alternate maintenance/recovery database access.

Remote preflight had 2,448 MiB available with a 2,288 MiB admission threshold; minimum sampled headroom during the private rehearsal was 2,023 MiB. The four app limits were 160 MiB, the three database limits 128 MiB and the proxy 80 MiB (1,104 MiB total steady-state limit). The 60-request remote loopback directory load at concurrency six completed all responses (291 ms median, 1,397 ms p95, 1,596 ms max). A separate tunneled browser-client load completed 60/60 (327 ms median, 545 ms p95, 1,279 ms maximum). These are separate fictional workloads under intentionally constrained CPU quotas. The initial cold catalog request and first Organizer connection failed closed and worked after warm-up; validate both routes and capacity under the final public resource envelope before accepting real users.

Three actual mode-0600 post-migration remote backups restored with matching representative inventories and read-only release marker. Runtime could not connect to the recovery DBs. Account DB outage produced failed Account readiness and an explicit unavailable directory while the independent Website home/pricing, Tournament and Profile readiness remained available; restart recovered the catalog. Actual browser layout and keyboard checks covered 1440x900, 390x844 and 844x390. Representative mobile Lighthouse on Website directory, Account login, Profile directory and Tournament public home scored 100 in Performance, Accessibility, Best Practices and SEO. A Website label-in-name defect was corrected and re-audited.

All temporary local and remote volumes, containers, networks, credential/dump directories, private proxy and temporary remote image references were removed. After cleanup the shared host had 2,433 MiB available, the seven existing League containers were up, and the private path and listener were absent. This is evidence for the private certification only; public DNS, shared ingress, persistent Production keys, real email, live payments and public promotion require separate approval.

## 0.13.1 .NET 10 LTS runtime upgrade

- Release tests 106/106 passed on SDK 10.0.405. NuGet audit found no known vulnerable packages from configured sources. Both Compose manifests and the exact official Linux image build were validated. Final ASP.NET Core and .NET runtimes: 10.0.16; non-root UID 1654.
- Replaced obsolete proxy-network and password-protected PKCS#12 loading APIs. The isolated public proxy accepted valid TLS requests; an untrusted peer supplying spoofed HTTPS forwarding received a 307 redirect. Public internal-path requests were refused, and authenticated mutation with missing CSRF was rejected.
- Applied the existing migration entrypoint to advance the migration-owned release marker from 0.13.0 to 0.13.1. No data model or grant changes. Protected mode-0600 pre/post dumps restored to separate runtime-denied databases with matching representative record inventories. The predecessor image and marker rollback then forward migration passed in the fictional fixture.
- The actual signed Owner handoff and private entitlement decision authorized creation of a fictional event. Its authenticated Organizer session and original event survived.
- All four products passed 1440x900, 390x844 and 844x390 browser workflow checks. The bounded fictional Website catalog read test completed 60/60 at concurrency six (12.7 ms median, 28.1 ms p95, 29.6 ms maximum). Account database outage returned readiness/catalog 503 while independent Website pricing, Profile and Tournament remained available; restarting the database restored catalog access.
- Final local image ID: `sha256:6d280275bb3b540ebeed66795b7d1f9aa73722ce7722337e0eb553a237d5ea4d`. This upgrade has local Production-mode acceptance only. Actual remote certification and public promotion require approval of the changed candidate.

A fresh Organizer handoff on .NET 10 obtained the signed private entitlement decision and retained access to the original fictional event. See the Platform readiness roadmap for the consolidated current audit evidence.
