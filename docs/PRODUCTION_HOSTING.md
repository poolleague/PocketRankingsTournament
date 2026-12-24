# Tournament Production-mode hosting

Version 0.13.1 development candidate. Run private Sandbox certification
before any Production launch. This manifest is an operational contract; it
does not authorize DNS, live secrets, provider activation or Production changes.

## Resource boundary

Use `docker-compose.production.yml` **standalone**, with a unique Compose
project and stable installation ID. The app uses the immutable validated
image reference. PostgreSQL uses a separate pinned image, private internal
network and volume. The app has no published host port and joins only its
own private database network plus one pre-created dedicated ingress network.
The approved reverse proxy attaches to ingress at **one exact address**.
The proxy is never attached to the database network. Do not share an
ingress network with another product or installation.

A legitimate proxy sets the original HTTPS scheme and uses a configured
host allowlist. The middleware accepts one forwarded hop from only the
explicit proxy IP. Direct callers cannot assert a trusted HTTPS scheme.
No wildcard host or proxy trust, and no plaintext session cookie.
Create the ingress network with `--internal` and an approved non-overlapping
subnet; any provider/integration egress requires an explicit separate
application-only gateway. Do not give the database or application a broad
public network to work around a routing failure.

The legacy local Compose manifest binds loopback and remains for fictional
Development testing. It does not configure the production key ring. Use
the Production manifest to validate the actual deployment posture.

## File-owned configuration

Set the non-secret values in `production.env.example` through a copy
outside the source checkout. Use exact image digests for deployment.
Substitute the approved environment, hostname, ingress network and proxy IP.
Stable `DEPLOYMENT_INSTANCE_ID` is part of the ASP.NET key discriminator;
renaming it intentionally invalidates all existing protected application data.

Create these per-installation directories in an owner-approved protected
host location, outside Git. The app container runs as the unprivileged
user from the validated .NET image. Verify its actual numeric UID/GID
before provisioning ownership. Do not use world-readable or world-writable
permissions, and never put real credentials in a Compose variable, shell
history, report, issue or PR. In Linux, application configuration, certificate
directory and key ring should be mode 0700 with files mode 0600 and readable
only by their intended service; the database secret is accessible only to
its database service. The app filesystem is read-only except its key ring
and ephemeral /tmp. The certificate and configuration mounts are read-only.
Missing source paths fail Compose instead of being created automatically.

The protected one-shot role provisioner and exact migration image prepare the product-owned schema. Production startup verifies the restricted runtime role and its release marker. The normal service has no schema-owner credential.

| Relative path | Required content |
|---|---|
| `secrets/postgres/password` | Unique database-only random password, read through PostgreSQL's password-file mechanism |
| `secrets/app/ConnectionStrings__TournamentDatabase` | Connection string for `tournament-db`, database `pocketrankings_tournament`, username `tournament_app`, using the corresponding isolated password |
| `secrets/app/Deployment__DataProtectionCertificatePassword` | Random password for this installation's session certificate |
| `secrets/certificates/current.pfx` | Password-protected current RSA 2048+ certificate with private key; purpose is session key encryption only |
| `data-protection/` | Writable stable directory for XML keys encrypted with that certificate |

Additional settings in `secrets/app/` use ASP.NET configuration keys with
double underscores as separators. Each filename is one setting; file content
is its value. Protected file settings take precedence over environment values.

- `Privacy__SuppressionHashKey`: a unique base64 key containing at least 32 random bytes.
- `Installation__Key`: approved exact installation key.
- If enabled: `PlayerAccess__Enabled`, `PlayerAccess__AccountConnectUrl`, `PlayerAccess__HashKey` (distinct base64 key), and `AccountIdentity__PublicKeyPem` (public RSA key only).
- If enabled: `PlayerProfileProjection__Enabled`, `PlayerProfileProjection__Destination` (private HTTPS), `PlayerProfileProjection__KeyId`, `PlayerProfileProjection__PrivateKeyPem` (RSA 2048+), and `PlayerProfileProjection__SourceLabel`.
- `PrivacyReceiver__Enabled` is separate from player access and projection. Keep it disabled until its dispatch contract and exact source key are activated.

Tournament uses its own installation-scoped signing key, with a fresh
key ID when rotating. Profile must register the new public key and an
approved overlap window before changing the producer key. The private
key never leaves Tournament. Organizer Account access uses a distinct installation signing key and
private live check; a player proof cannot grant organizer access.

The privacy suppression key must remain stable across restarts, restore, and
rollback. Changing it without an approved privacy migration would make
existing keyed suppression evidence unusable. Never rotate it casually.
A hash key change affecting sessions also requires a deliberate session
revocation plan. Do not copy keys between products, installations, or
Sandbox and Production.

## Certificate rotation and recovery

Generate separate session certificates and keep their private keys in the
approved secret store. The mounted PFX is not the Account/Tournament identity
signing key. Startup rejects missing certificates, expired current
certificates, insufficient RSA/hash keys, missing directories, plaintext XML
ring files or an unreadable existing key ring. A new ring is encrypted,
and a restart probes protect/unprotect before accepting traffic.

For a planned rotation, stage the new certificate as `current.pfx`, keep
the prior certificate with its password in the certificate directory, and
set `Deployment__DataProtectionPreviousCertificatePath` to its absolute
container path and `Deployment__DataProtectionPreviousCertificatePassword`
in app configuration. Validate decryption of existing non-revoked key files
and sessions across an app recreation. Retain necessary previous certificate
material while any retained encrypted key depends on it. ASP.NET rotates
its data-protection XML keys on its normal lifecycle; changing the certificate
does not magically re-encrypt existing files. Removal or rewrapping of old
key material requires separate verified recovery evidence and a retention
decision.

Never delete a ring to fix a failed startup. Recover the matching certificate,
key ring and stable instance ID from the approved secret recovery mechanism,
or perform an explicitly authorized session revocation. Database dumps are
separate from the protected key/certificate inventory; do not copy usable
authentication or provider secret files into ordinary database backup artifacts.

## Private Sandbox and promotion

1. Reconcile the exact Git candidate and CI checks. Record the app image
   ID/digest and PostgreSQL image before starting.
2. Verify the intended project, isolated database volume, dedicated ingress
   network, proxy address, file ownership/modes and no published host ports.
   Run `docker compose --env-file /approved/nonsecret.env -f docker-compose.production.yml config --quiet`.
3. Run the protected database-roles and database-migrate services to completion, then verify the readiness endpoint through
   the trusted HTTPS proxy, then restart/recreate only the app. Verify
   retained schema/data, keys and applicable authenticated sessions.
4. From an untrusted ingress peer, send a forged forwarded HTTPS header and
   verify a direct HTTP request cannot obtain an authenticated HTTPS response.
   Request an unlisted hostname and verify rejection. Verify the app serves
   HTTPS requests through the real configured proxy and secure cookies.
5. Stop only the disposable Sandbox database, prove web liveness remains
   available while readiness returns 503, and restore readiness on recovery.
   Record bounded public and authenticated load checks, responsive/accessibility
   evidence, security-negative results, container health and redacted logs.
6. Take a mode-0600 custom-format backup; verify inventory and restore to a
   separate disposable database, with the exact expected schema and row counts.
   A real restore after privacy requests must replay the durable deletion ledger
   before traffic is admitted.
7. Promote only the exact validated image after explicit owner approval. A
   previous compatible image and protected backup are rollback prerequisites.
   For first activation with no earlier Production image, remove the proposed
   routes on failure and keep the isolated database and encrypted key ring
   intact for diagnosis/recovery. No unrelated product restart.
8. Complete hostname/TLS, real email/provider activation, administrator access,
   monitoring/alerting, privacy/recovery, capacity and business launch gates.
   Record release evidence. Tags and public releases require separate approval.

The approved shared proxy may host different product routes, but coordinating
that proxy and public DNS is outside this hardening candidate. A private
Sandbox can use an independent proxy with fictional certificates and no real
email or payment delivery. The live health endpoints return bounded status
and never include database or connection details. Proxy access log rules must
omit/redact query strings and authorization/cookie headers, especially email
handoffs and callback correlation state.

## Tournament Organizer access

Disabled by default. Configure `OrganizerAccess__Enabled`, `OrganizerAccess__AccountConnectUrl` (fixed public HTTPS /organizer-access/connect), `OrganizerAccess__AccountCheckUrl` (distinct private hostname, HTTPS /internal/organizer-access/check), `OrganizerAccess__KeyId` (registered UUID), `OrganizerAccess__PrivateKeyPem` (installation RSA 2048+), `OrganizerAccess__HashKey` (base64 32+ random bytes), `Installation__Key` and Account's pinned `AccountIdentity__PublicKeyPem`. Hash differs from player and privacy keys. Private RSA differs from Account identity and Profile projection keys. Register only its public key in Account. Use a dedicated restricted app-only gateway with trusted TLS, exact origin, no published private listener and no database access. The browser callback is fixed at /organizer-access/complete under the sibling installation origin. The eight-hour local session rechecks Account on each protected operation. Public pages and player sessions do not require that decision. For rotation, register replacement public key and validity before switching the installation private key and ID; revoke old key once verified. Rollback preserves migration 009 and revocation evidence.

## 0.12.0 privacy delivery

PrivacyReceiver__Enabled remains disabled by default. Configure PrivacyReceiver__PrivateHost and PrivacyReceiver__PublicHost (distinct, both in AllowedHosts), Installation__Key, AccountIdentity__PublicKeyPem, PrivacyReceiver__ReceiptKeyId (UUID), and unique PrivacyReceiver__ReceiptPrivateKeyPem (RSA 2048+). Receipt key differs from Organizer and Profile projection keys. Register its public key only in Account. Public ingress refuses /internal/*, private route accepts only signed, current exact-installation directives. Restore must replay all completed privacy deliveries before re-opening the installation.

## 0.13.0 database role separation

Use the independent production manifest. The long-running app mounts only secrets/app and its session certificate/ring. The original product-local PostgreSQL bootstrap administrator remains the isolated DB administrator and is never supplied to the app. The one-shot database-roles service mounts secrets/postgres/password, migrator-password and runtime-password read-only; the separate database-migrate service mounts secrets/migration/connection only. Set the app connection file ConnectionStrings__TournamentDatabase to the pocketrankings_runtime login, and migration/connection to pocketrankings_migrator on this same product's PostgreSQL hostname/database. Distinct high-entropy passwords, protected 0700 owner directories/0600 readable-only files and app UID ownership are required; do not pass secrets as process arguments. The provisioning script transfers only explicitly known product schemas and rejects unexpected owners and elevated role memberships. It revokes public database CONNECT/TEMP and schema creation, granting the runtime only its own CONNECT.

Before upgrade stop the product app and protect a mode-0600 pre-change dump and named previous image. Run the reviewed database-roles and database-migrate services to completion before the app starts. Idempotent reruns reapply exact ACLs and stamp the release marker. Validate database, role grants, restored state and application readiness before reopening. For failed migration keep the application closed; recover forward by rerunning the exact reviewed migration. If rollback to a release that requires startup DDL is necessary, restore the protected pre-upgrade database into a separate product-owned recovery stack with its original bootstrap role; do not give the new runtime schema-owner privileges or expose a partially upgraded stack. Restore and replay applicable durable privacy directives before reopening.

Current grant verification additionally rejects alternate session roles, schema ownership/creation anywhere in the product database, and CONNECT to other databases in its dedicated PostgreSQL cluster. The bootstrap script revokes public/runtime CONNECT and TEMP on the default postgres and template1 maintenance databases. A recovery database is operator-private and must revoke runtime/public CONNECT before the normal app starts.

The private Sandbox launch exposed a PostgreSQL initialization timing race: the default socket-only health probe can succeed before the private TCP listener starts. The Production manifest now checks TCP loopback readiness and the protected role provisioner has a bounded private TCP readiness wait. Keep non-secret bootstrap scripts readable by their constrained helper (directory 0755, script/SQL 0644 inside the owner-protected deployment path). Bootstrap credentials remain 0600 and product-local.

## .NET 10 LTS upgrade

Use the official .NET 10 SDK and ASP.NET Core Linux images (Ubuntu-based defaults). The separately pinned product image retains non-root hosting and the existing session key ring/certificate contract. Version-lock the release image and keep the supported .NET 10 servicing patch current. The upgrade adds no service or paid dependency. Preserve existing keys and protected recovery evidence before changing application images. On an upgrade, stop the normal app and run the exact 0.13.1 migration entrypoint with the existing migration credential before recreating the app. For an approved rollback of this runtime-only change, quiesce the app, retain a protected backup and rerun the previous 0.13.0 image's migration entrypoint before opening the previous app. The marker changes; the schema does not.
