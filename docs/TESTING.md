# Testing

Run the checks from the repository root:

```powershell
dotnet build PocketRankingsTournament.slnx -c Release
dotnet test PocketRankingsTournament.slnx -c Release --no-build
```

The 102-test-case suite covers bracket validation, balanced seeding, propagated
odd-field byes, winner
and loser routing, final/reset shape, unsupported-format refusal, directory
classification, readable labels, the role matrix, fail-closed entitlement
claims, one-way lifecycle transitions, retained actor/reason evidence, schema
inventory, private-draft non-disclosure, daylight-saving boundary rejection,
Production denial of the fictional login, and database-enforced audit
immutability, competition creation, registration locking, manual-draw
validation, draw revisions, score advancement, optimistic concurrency,
same-winner corrections and director-confirmed downstream resets,
live-start/completion prerequisites, waitlist/check-in filtering, table
assignment, ready/called/in-progress transitions, active-table conflicts,
round-robin pair coverage and standings, eight-player loser routing,
if-needed-final activation, informational payout locking, visibility,
formula-safe exports, explicit forfeit winners, derived completed placements,
and exact event/match assignment behavior, temporary live-code generation and
hashing, one-time disclosure, anonymous private-event viewing, rotation,
revocation, archival shutdown, malformed-code refusal, local QR rendering, and
the PostgreSQL live-link constraint contract. Version 0.6.0 additionally covers random readable deleted-player labels, idempotent privacy delivery, and anonymization schema safeguards. Version 0.7.0 verifies a valid signed directive and refuses disabled-receiver, wrong-audience, wrong-installation, and expired-token attempts. Version 0.8.0 accepts only a current Account proof bound to the exact Tournament installation and `player_free` registration purpose, while rejecting wrong-installation, wrong-purpose, wrong-access, expired, and tampered proofs. Schema checks require keyed state, hashed sessions, one Account registration per person/competition, and no email or password fields. Version 0.9.0 additionally verifies body-bound result attempt signatures, Production HTTPS enforcement, link-cascade privacy, and absence of contact or private-key fields from the outbox schema.

Runtime checks must additionally verify anonymous organizer denial, Owner and
Tournament Director mutation access, Scorekeeper mutation denial, CSRF failure,
private-draft non-disclosure, a complete draft-to-archive history flow, and
desktop/390px layouts, Help, print styling, and CSV downloads. Docker validation
must apply all nine PostgreSQL migrations
twice, verify constraints/triggers/indexes including unique privacy token receipts, call `/health`, and prove database
state survives an application-container restart before deployment review.
The operational walkthrough must create a competition, register at least four
fictional entrants, publish a draw, record one result, confirm downstream
advancement, and confirm a stale version is rejected.
For double elimination, run odd and power-of-two fields through completion and
verify the reset final activates only after the elimination-side finalist wins
the first championship match. For round robin, verify every pairing occurs
once and that standings update from confirmed results.
Live-link runtime validation must also prove the raw code is absent from the
database and audit output, old addresses fail after rotation, expired,
revoked, and archived addresses return the same 404, and the activation,
copy, and QR controls are usable by keyboard at desktop and 390px phone widths.

The 2026-12-17 disposable PostgreSQL 17 walkthrough applied migrations 001–007,
reapplied them after an app restart, returned healthy status on the isolated
network, and atomically created an Account registration, hashed local session,
one-time proof receipt, audit entry, and consumed state. A bounded client then
proved the first proof returned 302 and incremented registration count, while
the identical replay returned the neutral problem page and left the count
unchanged. All identities and keys were fictional and memory-only.

The 0.9.0 isolated producer/consumer walkthrough exercised the normal Owner
completion endpoint for a four-player field with three verified links, signed
worker delivery, a staged result applied at Account sign-in, audited Owner
requeue, duplicate refusal, Scorekeeper denial and CSRF refusal. A final
250-event run drained in 125.7 seconds with zero failed events and 250 unique
consumer results. Tournament readiness sampled at no more than 5 ms; Profile
directory at no more than 85 ms. Both disposable database dumps were mode
0600 and restored successfully. These local results do not certify deployment.

Version 0.10.0 adds 15 tests to the preceding 73: explicit proxy/host
allowlists, independent hash and valid RSA key configuration, encrypted ring
recreation and certificate overlap, installation separation, plaintext/missing
certificate rejection, and antiforgery inclusion on player forms.

The GitHub workflow repeats Release build, tests, dependency advisories, and
Compose configuration on pushes and pull requests. It is evidence only and
does not deploy or authorize Production.

Version 0.11.0 adds 12 cases (100 total) for browser-secret binding, exact audience/purpose/installation, tamper/expiry/generation and fresh signed private response handling. Local acceptance includes anonymous and wrong-role denial, CSRF, concurrent replay, first-Owner conflict, logout/expiry, cancellation, key and generation revocation, Account outage and restart, independent free-player registration, real Owner event creation, protected migration/backup restore and bounded access checks.

Version 0.12.0: Added two receipt signing and private ingress/key isolation tests to the 100 prior cases. Validate actual signed erasure, linked player session and outbox suppression, retained brackets/history, duplicate/concurrent delivery and registration denial after erasure. Include separate installation fanout and outage/replay evidence. Release suite: 102 cases.

Version 0.13.0 validates the migration-only entrypoint, protected migration/bootstrap mounts, explicit role ownership and runtime release-marker check. The integration gate must prove fresh provisioning and legacy ownership transfer, exact role ACLs, failed DDL/truncate/operator actions under the runtime identity, protected pre/post restoration and the normal cross-product product workflows with restricted roles. Test only fictional protected data and temporary certificates.

Version 0.13.1 targets `net10.0` in application and test projects and validates the pinned .NET 10 SDK, supported hosting-security APIs, Linux .NET 10 container, previous-candidate upgrade, encrypted session/antiforgery continuity, proxy spoofing, availability, responsive browser and protected recovery checks. Preserve the complete 106-case Release inventory.
