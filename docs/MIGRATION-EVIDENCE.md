# Warmane package intake and review

This is the **portal-only review stage**, extending [lifecycle discovery](CHARACTER-LIFECYCLE.md). It does not create, restore, overwrite or grant a game character. The [Exporter Addon handoff](plan/TRANSFER-ADDON-HANDOFF.md) is deferred; the native staging/importer/receipt API belongs to a separate server-development session. All runtime effects remain disabled, including after GM acceptance. No native source, game schema, container, network or server configuration changes are required.

## Player and GM workflow

1. A realm GM enables Warmane discovery and admitted source realms in `/admin/migrations`; default is off. Existing account/level limits still apply.
2. The signed-in WotLK account creates a source request in `/account/migration` and requests a bound capture code, valid for 24 hours. An expired code can be replaced before a package has been accepted.
3. Upload one bounded password-encrypted review package and choose the **new** destination name. A wrong password, malformed package, wrong capture/source or unavailable public reader leaves no partial snapshot. The password is never persisted, queued, returned or logged; the form clears it after an attempt.
4. Functions independently reads the fixed Warmane summary endpoint and compares level, race/Class/gender, equipped ItemID multiset and exact profession skill values. Public mismatch blocks confirmation. Public matching never proves source ownership or the hidden sections. All section details remain player-reported.
5. Inspect all 14 required sections and their counts. Missing/unavailable is rejected rather than treated as empty. Complete-empty is allowed; only inapplicable combat-pet sections may be `not-applicable`. Details and nested lists are paged in groups of 25; the request grid never receives raw snapshots.
6. Confirm the immutable preview. A realm GM explicitly accepts the reported source identity and publicly uncheckable data or rejects the package. Notes are optional. Actor, time, exact plan digest and identity acceptance are retained. Decision retries bind the actor/request ID and original decision; a changed retry is rejected.
7. Acceptance atomically reserves the accepted source key across all accounts and destination realms. The UI states that the character **has not been created**. A reviewed package is not a native execution plan or a provider attestation.

A package cannot be edited in place. Cancel and create a fresh request to change content/name or resolve policy changes, expired evidence or public mismatches. Admission checks repeat inside persistence transactions. Evidence older than 24 hours and changed policy revisions cannot be confirmed/approved. Cancellation releases a reserved claim. Consumed/uncertain claims cannot be cancelled or deleted through the portal; their tombstones are retained for the future native receipt flow.

Before future native execution, destination compatibility, name/slot availability and native capability fingerprints must be checked and included in a new executable plan. Any changed plan requires confirmation and approval again. No approval in this stage can bypass that gate.

## Receiver/test contract v1

The admitted receiver is a **review-format adapter**, not a claim that a compatible stock-Lua addon exists. This choice does not settle the deferred addon's KDF responsiveness, randomness, crypto-library selection or packaging. Addon acceptance requires real stock 3.3.5a tests and interoperability; a later versioned reader may be needed. No plaintext/Lua execution/ZIP fallback exists.

- Transport: one compact JWE string, `.jwe` or UTF-8 `.txt`; maximum 3,000,000 characters, 2,000,000 decoded bytes, JSON depth16. The UI trims file-edge whitespace; the HTTP body cap is 3,010,000 bytes. Upload uses a private Functions POST, never URL parameters.
- JOSE: pinned [jose-jwt5.3.0](https://www.nuget.org/packages/jose-jwt/5.3.0), MIT. Protected header is exactly `alg=PBES2-HS512+A256KW`, `enc=A256GCM`, `typ=realmportal-transfer-review+jwe`, `p2c=210000`, `p2s` with8–64 salt bytes. No compression, remote keys or algorithm negotiation. The library's PBES2 cap is explicitly set to the admitted fixed count; no unbounded client-controlled work. Up to two unlock operations run concurrently; persistent per-request throttling allows ten attempts per15minutes. Capture/actor checks precede password processing.
- Payload is camelCase `MigrationPayload` in [the typed contract](../src/RealmPortal.Contracts/MigrationEvidence.cs): `version:1`, `requestId`, `captureCode`, `source:{guid,realm,name,level,race,class,gender}`, `collectedAt`, `sections`, `synthetic`. Unknown contract members and duplicate JSON keys are rejected. Source GUID is nonzero uppercase `0x` plus16hex digits, still applicant-reported.
- Each section has `key`, `state`, `observedAt`, `entries`. Required keys: equipment, inventory, bank, keyring, completed-quests, active-quests, achievements, combat-pets, companions, mounts, skills, spells, professions, talents. Observations must belong to the capture window.
- Equipment/inventory/bank/keyring entries require positive `itemId`, `count`1–1000, globally unique `instance`, and `slot`0–255. Additional observed instance/container fields remain available for review; this stage does **not** certify their native compatibility. Scalar quest-history/spell/mount/companion arrays contain unique positive IDs. Professions require canonical `name` and exact `skill`1–450 with reported recipe fields. Other section objects require a positive `id`, retaining bounded objective/criteria/build/pet fields. Equipment max19, active quests25, combat pets10, profession entries8; other per-section limits are enforced by the reader.
- Duplicate item instances are rejected. Native container graph, DBC, spell, recipe, pet, quest/reward and achievement semantics remain a future importer validation gate. Structural intake is not destination compatibility.
- Our fixtures use `synthetic:true`, which Native mode refuses. Native cannot fall back to Dummy state or export a simulated real account.

The independent Node `jose` test library creates synthetic envelopes that the .NET reader opens in HTTP/browser tests. This verifies standard-library interoperability; it is not addon, Warmane ownership or native import acceptance.

## Persistence, deployment and recovery

`MigrationEvidenceReview` adds only `realmportal.portal_migration_evidence` and `portal_migration_claims` through EF. Request FK deletion is restricted. The original JWE, canonical private snapshot, capture and review history are encrypted at rest using existing `Native.SecretsKey` protection. Preserve that key and database together; no player password is needed for an authorized GM's later review. The portal operator can access admitted data through these permissions.

Envelope, canonical payload and frozen review-plan digests are distinct. Source claims use `warmane:<canonical-source-realm>:<accepted-guid>` with binary uniqueness, not the file digest. Ordinary runtime CRUD grants suffice; reviewed DDL is applied with the operator migration identity, `ApplyMigrations=false` remains. No extra permanent service or worker is introduced.

Back up the own database and existing keys/config, apply the reviewed additive migration, then replace **only** the Web and Functions images in the existing stack/network. Rollback old images while retaining additive tables and reservations; do not erase claims to retry. Keep migration disabled if the operator is not ready to receive real packages.

Local checks use the guarded MySQL fixture and explicit Dummy Docker pair. `tests/api/migration-evidence.spec.mjs` verifies independent JOSE interop, authorization and confirmation/review; `tests/ui/migration-evidence.spec.mjs` walks file upload, bad-password recovery, nested paging, GM acceptance, all locales and templates. Synthetic requests are cancelled after tests.
