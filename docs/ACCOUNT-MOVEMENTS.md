# Account merge and character transfer

Introduced in 0.6.0-RC2. The existing `/account/game-accounts` route uses typed Functions endpoints instead of the old local preview command. This release includes preparatory native consent and complete explicit Dummy simulation; the native execution boundaries below remain in force.

## Player flow

1. The source WotLK account selects Character Transfer and an owned character, or Account Merge for the whole account. The corresponding service must be enabled in admin service settings; existing `transfer`/`merge` prices apply.
2. Create a private invitation, valid for 24 hours. Share its 64-character code with the destination owner. The code is not an approval and does not appear in an email or URL.
3. The destination signs in with its own WotLK account and joins using the code. A second account cannot replace the bound destination. The source cannot join its own request; no public account search exists.
4. Either party requests a 15-minute frozen preview. It shows both accounts, selected realm/GUID scope, service fee, eligible SHARD carry for a merge, blockers and consequences.
5. **Each account approves independently**, with its current WotLK password and enrolled TOTP. A GM cannot approve for either party. The source invitation and destination join never count as approval. A changed scope, fee/policy, account credentials/factor/email, or expired preview requires both approvals again.
6. Either party may cancel before execution. A fresh preview clears both approvals. A merge's final UI action is offered to the destination account, so retiring the source does not interrupt the operator's active page.

The source keeps its wallet/profile/daily reward on a single-character transfer. A merge moves all included source characters and the remaining SHARD after its fee; destination credentials, email, MFA, profile and privileges remain its own. The source is retained for history and retired, without login or new character creation. No new daily reward allowance is created.

## Current execution boundary

Explicit **Dummy** mode has a complete in-memory simulation: same character IDs and content, fee and balanced SHARD entries, idempotent completion, preserved history and retired source login refusal. Dummy defaults enable the two request types. Online characters, pending services, insufficient SHARD, target slots and market custody block execution. Restarting Dummy resets its simulation; it is not native execution or durable production storage.

Native mode persists real invitations, previews, separate fresh account proofs and audit records in the portal's own EF/MySQL database. It reads actual owned characters, wallets, configured prices and pending portal orders/payments/custody. **Native execution is still gated.** The inspected `mod-portal-trade` API1 supports per-character custody, but its consumer adapter and live acceptance are not yet active in this candidate. Account-wide permanent source retirement additionally needs a separate native contract. The exact [assessment and handoff](plan/ACCOUNT-MOVEMENTS.md) must be implemented in the separate server session; this repository never edits or rebuilds native code.

Both recorded approvals cannot bypass these gates. A future executor must regenerate the native-bound preview and obtain both approvals again; preparatory approvals are not authorization for a newly introduced scope.

## Persistence and HTTP

Migration `20261220163104_AccountMovementConsents` adds only `portal_account_movements` in the existing separate portal schema. It contains account references, invitation hash and encrypted redisplay value, the current frozen plan, credential fingerprints and two approval bindings. Passwords and TOTP codes are never persisted or logged. A portal configuration-row lock serializes request updates; participant/domain checks and optimistic revisions also apply. The actual approving account and plan hash are recorded in the existing operation journal. Native schemas receive no DDL or owner updates.

Authenticated Functions routes:

- `GET account-movements?page=1`: bounded list, with the two public service-enable flags; no invitation secrets or full plans in list rows.
- `GET account-movements/detail?id=…`: participant-only detail; invitation secret only for its source before destination join.
- `POST account-movements/create`: request ID, kind and optional realm/owned character.
- `POST account-movements/join`: invitation code; destination identity comes from its own session.
- `POST account-movements/actions`: exact request revision and plan binding for preview, approval, cancellation or supported execution. Approval credentials are transient HTTP body fields.

Security-only sessions are refused. Native uses normal Functions bearer-session validation; `X-Demo-*` headers do not authenticate native users. The Web remains an HTTP client and never accesses SQL or native SOAP directly.

## Verification

Focused .NET tests cover both-account consent for merge and transfer, invitation ownership, outsider-GM refusal, fresh password/TOTP and replay, preview/account drift, expiry, blocked native execution, Dummy retirement and SHARD conservation. The MySQL fixture checks encrypted invitation persistence, concurrent receiver binding and journal evidence across store instances. HTTP/browser tests exercise the real separate Dummy Functions host and private source/destination sessions, without executing asset transfers in the shared browser fixture.

The native Trade API1 command builder/parser is a tested protocol foundation, **not an activated `ITradeAssetExecutor`**. It binds physical storage/auth-domain/environment/realm and original principal context, uses birth and native revisions, and distinguishes finalizing/unknown from durable terminal receipts. No new command name or native capability is invented.
