# Trade candidate verification

Scope: portal-owned EF/MySQL custody and operation state, shared wallet holds/settlement, typed Functions API, synthetic player/admin UI, explicit native readiness. Branch `feature/native-trade`; this candidate is not a native marketplace release.

## Local verification

- Release solution build: passed with zero warnings/errors.
- Full .NET suite: **737 passed, zero failed/skipped**. Includes 15 Trade persistence/rules cases on the guarded local MySQL database and two isolated SQL boundary experiments.
- Trade persistence covers duplicate requests and changed-payload conflicts, exact snapshot persistence, one winning buyer, once-only debit/credit, held unknown delivery, inspection after lost reply/lease, expiry/return, ownership/revision/policy/receiver/funds validation, audited policy changes and rejection of generic manual settlement bypasses. The asset executor in these tests is a fixture, not a running worldserver.
- SQL experiments verify same-connection cross-schema commit/rollback and deliberately demonstrate that an offline flag does not exclude a later simulated stale save. They do not prove a native session exclusion protocol.
- Full HTTP/browser regression: **105 passed**, including all 14 new Trade API/UI/fault cases. The native-shaped Store/journal/profession tests use their existing fixtures; this run is not live game integration. The existing Store tooltip test now moves the pointer away before its separate keyboard-focus scenario, preventing two intentionally open tooltips from contaminating the assertion.
- Separate account/profile/session security browser suite: **9 passed**.
- Five locale catalogs: **1,861 keys each**, matching placeholders; **95 protected WoW terms** checked.
- Web and Functions Docker images build and both isolated containers become healthy. This is a local development pair, not a published release or Monster deployment.
- `git diff --check`: passed.

## UI correction verdict

The Impeccable reviewer returned **ship** for the four requested corrections after refreshed authenticated captures in Dalaran, Icecrown and Chronicle at widths 1,440 and 390. The first listing and price appear within the initial 390x1,000 viewport. Loading locks filters and hides old rows; failed reloads clear obsolete results while preserving the query for retry. Accepted 50-digit prices wrap in the grid and confirmation. Disabled purchase buttons expose the reason, including insufficient SHARD for complete characters and online receivers.

Focused proxy-backed browser tests use the actual isolated Dummy Functions and a temporary local Web process. They inject delay/failed reads and discard a create response after its effect; retry uses the original request ID and retains one custody record. Captures also cover successful empty results, long prices and all five languages. The initial unauthenticated first-viewport harness output is excluded from Trade approval. This is a Verdict Pass on the four corrections, not whole-surface, full-accessibility or live-marketplace certification. DESIGN.md and its sidecar remain unchanged.

## Automated verification scope (before deployment)

No live game transfer, live native login-race test, real purchase or production migration/deployment was performed. No server/core/module code, existing native image or Monster stack was changed. The native executor is deliberately unavailable, including when a GM enables all Trade categories. Dummy state is synthetic and process-local; only the portal EF repository's restart/recovery behavior is covered by the persistence tests. Source/live inventory was inspected read-only against core `57cb2dc51d0b7575d939ad42a2439838714bf415`, native release `2026.12.17-Mortoize-RC1`.

## CI follow-up

Push run107 passed. PR run108 exposed a browser-test sequencing race at the character-to-item filter change: the next search was entered before the prior filter response had rendered. The test now waits for the old character detail to be invalidated and the new result grid to appear before searching. Its original one-result and purchase-blocker assertions remain unchanged. All three fault tests passed across three consecutive repetitions (9/9) after this correction. The follow-up GitHub runs are tracked with the deployment evidence; a successful local run is not reported as a successful PR run.

The later, separately authorized Monster rollout is recorded in [Trade deployment](TRADE-DEPLOYMENT.md). It applies the portal-only migration and two candidate images; it does not activate native Trade movement. Both CI runs of the deployed source passed.
