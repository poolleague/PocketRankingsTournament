# Pocket Rankings — Tournament

Runtime and test projects target .NET 10 LTS. The repository pins the .NET 10 SDK feature line in `global.json`; the official .NET 10 container can build the product without a host SDK installation.

Tournament product for the Pocket Rankings platform: brackets, matches,
and results, isolated from League per
`PocketRankingsPlatform/PLATFORM_AGENTS.md` Section 1.

Keeps its own local participants and optionally links a person through the
Account-owned `PersonId` contract. It never references League teams or queries
another product's database.

## Structure

Matches `PoolLeagueWeb`'s layout: the actual project lives under
`src/PocketRankingsTournament/`, with `docs/` and `tests/` at repo root.

## Status

The application now includes a public tournament surface plus Tournament-local
administration, retained history, competition setup, entrant registration,
versioned draw publication, score entry, bracket advancement, and
Account-verified player self-registration on
`codex/account-player-registration-v1`.
Development provides fictional Owner, Tournament Director, and Scorekeeper
identities for permission testing. Production administration deliberately fails
closed until the separate Account identity handoff receives approval; this repo
does not implement or store passwords. See `AGENTS.md` for repo-specific rules,
`docs/CURRENT_RELEASE_HANDOFF.md` for current state, and
`docs/COMPETITIVE_RECON.md` for the product research behind the roadmap.

Single elimination, double elimination, and single-cycle round robin are the
operational competition engines in version 0.5.0. Directors can run table
calls, publish payouts for display, correct dependent bracket paths with
retained evidence, print the public draw, export safe local records, and issue
temporary `/live/{code}` venue-display links with locally generated QR codes.
Only a one-way hash of each short code is retained; links expire, can be
rotated or revoked, and end automatically on archival. Swiss
and group-to-finals remain modeled roadmap formats; the application refuses to
generate them rather than producing an incorrect schedule.

Version 0.6.0 adds the Tournament side of irreversible player-data opt-out.
When a linked Account identity is removed, retained brackets and results keep
working under a random installation-local “Deleted player …” label and no
reverse mapping remains. Version 0.7.0 adds a disabled-by-default receiver that
verifies short-lived Account signatures, exact purpose/audience/installation,
and replay tokens. Live Account dispatch and receiver activation remain gated.

Version 0.8.0 adds a separate player-only Account handoff. A verified player
can register for an open competition, receive a Tournament-local session, and
view their registrations. Identity is linked only through Account's PersonId;
email, credentials, Account sessions, and payment state never enter Tournament.

Version 0.9.0 adds a disabled-by-default result projection outbox. Completing a
competition queues one signed versioned result for each Account-linked
participant. Delivery retries asynchronously, never blocks Tournament, and
exposes only bounded Owner status/requeue controls. Walk-ins remain local and
no contact, credential, payout, bracket, or score-sheet data is projected.

Version 0.10.0 adds fail-closed Production hosting with a trusted ingress
proxy, exact host allowlist, encrypted persistent installation-specific
session key ring, mounted secret files and a private deployment manifest.
See `docs/PRODUCTION_HOSTING.md` before Sandbox or Production installation.
Organizer-added walk-ins remain valid and are never matched by name. Player
registration is disabled until an installation's exact Account callback and
verification keys are configured.

Start with `docs/OPERATIONS.md` for the tournament-day workflow and
`docs/LAUNCH_CHECKLIST.md` for the remaining environment decisions and launch
gate. Runtime dependency purpose and licensing are recorded in
`docs/THIRD_PARTY.md`. No DNS or deployment has been configured.

Version 0.11.0 adds verified Tournament Owner sign-in with a browser-bound challenge, atomic local Owner link, revocable organizer session and a fresh signed Account decision on each protected operation. Public tournament views and free-player registration remain independent. Configuration and rotation are in `docs/PRODUCTION_HOSTING.md`.

Version 0.12.0 adds installation-signed non-identifying privacy receipts, exact private ingress and race-safe suppression against player registration. Retains competition data, removes Account player links and associated outbox/session data, redacts player-bound audit details while preserving organizer identity.

Database hosting: the one-shot migration service reuses existing idempotent schema contracts and stamps its exact release marker. The normal application validates the restricted runtime identity and marker before startup. See docs/PRODUCTION_HOSTING.md.
