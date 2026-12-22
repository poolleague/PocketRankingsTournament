# Tournament Launch Checklist

Version: 0.12.0 Privacy-delivery development candidate

Passing this checklist provides evidence for an owner launch decision. It does
not itself authorize DNS, secrets, Sandbox, Production, tags, or a public
GitHub Release.

## Decisions and external prerequisites

- [x] Approve the initial player-registration Account token contract: issuer,
  Tournament audience, installation binding, five-minute expiry, replay,
  outage behavior, and local-session revocation.
- [ ] Approve Production signing-key storage, rollover overlap, and rotation
  operations before activating the receiver publicly.
- [x] Implement disabled-by-default verified player registration, keyed state,
  replay receipt, local session, and Account-linked entrant creation.
- [x] Implement the disabled-by-default signed receiver and replay-resistant receipt contract.
- [ ] Approve the exact private receiver destination and explicitly activate it with controlled key distribution.
- [x] Implement and locally validate Account receipt persistence, retries/dead-letter handling, private status and controlled recovery.
- [ ] Configure actual private status monitoring and alerting before public activation.
- [x] Implement disabled-by-default signed Player Profile result projection,
  bounded retries, Owner status, and audited exception requeue.
- [ ] Approve the exact private Player Profile destination, source registry,
  signing-key custody/rotation, monitoring, and explicit activation.
- [x] Implement the approved verified Owner handoff and fresh, fail-closed private entitlement checks. Tournament performs no checkout or subscription charging.
- [ ] Approve and certify the exact private gateway and installation signing-key registry before public activation.
- [ ] Select the Tournament Sandbox and Production hostnames and approve DNS
  changes separately.
- [ ] Provide isolated Sandbox/Production PostgreSQL credentials through the
  host secret mechanism; never commit or print them.
- [ ] Approve the exact Sandbox deployment candidate before operating the host.
- [x] Implement fail-closed Production hosting and encrypted persistent
  installation-specific session protection.
- [ ] Approve the actual host secret store, ingress network and key/certificate
  custody, monitoring and rotation procedures in `PRODUCTION_HOSTING.md`.

## Exact candidate gate

- [ ] Working tree is clean on a feature branch and HEAD equals the pushed
  GitHub branch.
- [ ] Release restore/build/test pass with zero warnings and all documented
  tests; the dependency advisory scan reports no vulnerable packages.
- [ ] Compose configuration resolves with a process-only fictional validation
  password and exposes PostgreSQL on no host port.
- [ ] All migrations `001` through `009` apply twice to a fresh isolated
  PostgreSQL container and the migration ledger contains each exactly once.
- [ ] Create a Tournament record, restart only the app container, and confirm
  event, draw, result revisions, status history, payouts, and audit evidence
  persist.
- [ ] Preserve a named protected database backup and verify its inventory and
  restricted permissions without printing credentials or participant data.
- [ ] Record the exact rollback application image and prove a restore in the
  isolated Sandbox stack.
- [ ] `/health/live` and `/health/ready` pass; stopping PostgreSQL leaves live
  healthy and ready unhealthy without leaking connection details.
- [ ] Anonymous organizer access, missing/expired entitlement, wrong event,
  wrong match, wildcard forgery, missing CSRF, stale result, private UUID, and
  archived publication attempts all fail safely.
- [ ] Live-link code is absent from PostgreSQL/audit evidence; activation,
  copy, local QR, anonymous viewing, expiry, rotation, manual revocation, and
  archival revocation pass, with uniform 404 responses for invalid links.
- [ ] Owner, assigned Director, and assigned Scorekeeper workflows pass at
  desktop, tablet, and 390px phone sizes with keyboard navigation, visible
  focus, no horizontal document overflow, no console errors, and a readable
  print preview.
- [ ] Single elimination, 3/5/8-player double elimination, reset final, and
  even/odd round robin complete correctly with public results and standings.
- [ ] A bounded local concurrency smoke run keeps health responsive and creates
  no duplicate results or overlapping active table assignments.
- [ ] A separate-network producer/consumer run proves signed delivery,
  idempotency, staged-before-sign-in replay, outage retry, and Owner requeue;
  250 queued events remain bounded and Tournament completion stays responsive.
- [ ] README, Help, code outline, database, authorization/history, testing,
  deployment, third-party inventory, version, changelog, and current release
  handoff match the exact candidate.

## Owner-gated promotion

- [ ] Obtain explicit Production application/database approval after the exact
  Sandbox candidate passes.
- [ ] Promote only the Git tree and image that passed, without rebuilding or
  modifying the candidate.
- [ ] Verify schema, containers, isolation, public endpoints, version,
  authenticated organizer flows when an already-authorized account exists,
  logs, and recovery evidence.
- [ ] Obtain separate approval before creating an immutable version tag or
  GitHub Release.

Local evidence on 2026-12-17 now covers PostgreSQL migration execution and
idempotent app restart through migration 007 plus an atomic player-registration
and replay walkthrough. Protected backup/restore, readiness behavior during a
database outage, complete browser/accessibility matrices, and bounded load
remain unchecked and therefore still block deployment review.

The 0.9.0 local projection phase separately proved migration 008,
producer/consumer completion, retry, sign-in replay, 250-event bounded
delivery and a protected database restore. The full deployment checklist
still governs the later exact Sandbox/Production candidate.
