# Account merge and character transfer

Accepted product decisions, 2026-12-20. Portal implementation follows the published native module; this task never edits or rebuilds native server code.

## Independent consent

Both the source and destination WotLK accounts must independently approve **both account merge and character transfer**. Creating a request, joining an invitation, owning both accounts, or having GM rights is not the other account's approval. Each approval requires the approving account's current password and its enrolled TOTP, through the existing account-security service. Credentials/codes are never persisted in movement rows, receipts, URLs or audit data.

The source creates an expiring invitation; its recipient signs in with the destination WotLK account and joins using the invitation secret. No public account directory or arbitrary target-account ID is accepted. Joining only establishes the destination. Both parties then approve the same frozen revision: identities, selected GUID/birth/realm, source ownership and native manifest, destination, policy/price and all consequences. Material drift, account credentials/factor changes or expiry invalidates both approvals. A GM may inspect scoped audit data and suspend a request but cannot approve for either party.

## Character transfer

One original character GUID changes ownership in its existing realm. All GUID-owned content is preserved by native escrow; neither account's credentials, profile, wallet, entitlements, GM access nor daily reward moves. Native API1 reserve/commit/status/return is used with the exact source birth/revision and persistent scope/principal/request binding. Offline/loading/save/bot, pending jobs, guild/team/AH/mail, faction and capacity restrictions come from the actual native adapter. A portal preview alone is not a native admission lock.

The durable sequence is both consents -> native reserve intent -> reserved receipt -> destination disposition intent -> committed receipt -> own-DB completion. After uncertain dispatch, inspect the original request. A proven rejected commit preserves source custody and offers a separately authorized return; unknown never permits blind resend, refund or recreating a character. Finalizing is pending until native cache/count finalization completes. Material custody-manifest drift requires a new preview and both approvals before a new disposition request.

## Account merge

The source and destination remain the same existing WotLK identities. The destination keeps its credentials, email, MFA, profile and privileges. The exact source-character manifest spans the whole auth domain, with each configured realm accounted for. Pending payments/disputes, SHARD holds, Trade custody, FF reservations and other jobs block the preview. Neither bans nor GM privileges are bypassed or inherited. SHARD moves through an exactly-once balanced ledger; historical orders retain their original owner and an explicit successor reference. Daily reward use is carried forward without creating a new allowance.

After completion the source account remains for audit/history but is **permanently retired: no portal/game login and no new character creation**. A portal-only disabled flag or a normal ban plus offline SQL reads cannot prove this across existing game sessions, character creation, account recovery and every realm. No password replacement or raw account-owner UPDATE is used as a substitute.

The inspected native Trade API1 moves individual characters and protects their custody/capacity. It has no account-wide batch-freeze/retirement command. Therefore native account merge execution remains unavailable until a separate server session implements and publishes that boundary. The portal can still provide real invitations, frozen previews, independent consent, expiry/cancellation, own EF persistence and truthful readiness; explicit Dummy fixtures can exercise the orchestration without claiming native completion.

## Required native handoff for merge

An auth-domain-scoped batch operation must durably bind both accounts and the exact cross-realm character manifest. It must acquire source admission across auth/world login/loading, logout/save completion and character creation/deletion, recover protection before accepting game traffic, reject concurrent native/portal asset jobs, and provide idempotent freeze/status/release/retire receipts. Retire permanently fences the source identity and existing sessions/creation on every realm; replay, restart, renamed credentials and recovery cannot reopen it. The source is not deleted. Destination per-realm capacity/faction/cache/count checks remain native.

Functions owns the batch saga and SHARD ledger. Unknown or partially transferred batches remain explicitly in recovery, with original receipts and no pretend global rollback. The server session must supply concrete syntax, API/schema versions, paired source/image pins and isolated login/create/save/restart concurrency evidence before activation. This document's verbs are requirements, not commands to call.

## Actual Trade module baseline

Read-only inspection: [mod-portal-trade commit 1d64223](https://github.com/mortoize/mod-portal-trade/tree/1d64223e16af43bf255268c156fe068116a56b06), [API](https://github.com/mortoize/mod-portal-trade/blob/1d64223e16af43bf255268c156fe068116a56b06/docs/API.md). It implements item/gold/character API/schema1, `portaltrade` with bounded typed options, physical `storage_id`, auth-domain/environment/realm and SOAP-principal namespaces. Preview is asynchronous; status/receipt and current escrow revision are separate. Partial stacks and mail delivery are unsupported. `completed` plus durable exact-effect proof is required for settlement; `finalizing`, `NOT_FOUND` and nondurable responses are not completion or no-effect proof.

Follow-up inspection of [main cc0e83e](https://github.com/mortoize/mod-portal-trade/tree/cc0e83e029760867dd4f4e6781add50e4fce01ed): API1 syntax and receipt semantics are unchanged. The module now supports explicitly configured retained offline realms through `PortalTrade.ParkedRealms`; capacity includes their retained character counts, while online or unknown other realms still refuse admission. Character-store connections use module-local `REPEATABLE READ`, including reconnects, without changing global MySQL isolation. The portal must discover the deployed capability and preserve these native admission decisions; configured portal realms alone do not prove native readiness.

Monster read-only inventory at 2026-12-20 16:14 UTC still identified world core `e1796dbe3d5f96352bd148c326772e1d3d6ebfd4`, without the new Trade source pin in its lock. Another server session is activating the module. Re-probe actual capabilities before enabling any native kind; do not modify native configuration or restart it from this portal session.

Later same-day read-only verification confirmed activation by the separate server session: world core `e3c7b1b998915bac026f84fb06c63d5d9bb2def9`, image digest `sha256:c622ed0c2450e9caec5837f6d2539675cba6afc3ac5a3ec19ede97caeac6fca5`, and module source pin `cc0e83e029760867dd4f4e6781add50e4fce01ed` (`0.1.0-RC1`). The existing SOAP principal's capabilities returned API/schema1, `status: ready`, new reserves enabled and item/gold/character support; partial stacks and mail delivery remain false. Retained realms are `2,3`. This establishes deployed command availability, not portal consumer settlement or destructive game acceptance. No native mutation or restart was performed by this portal task. The consumer adapter and account-wide retirement gate above still apply.
