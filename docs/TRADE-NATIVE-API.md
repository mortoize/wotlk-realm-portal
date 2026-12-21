# Native Trade API1

## Supported baseline

The module exists: [mortoize/mod-portal-trade at cc0e83e](https://github.com/mortoize/mod-portal-trade/tree/cc0e83e029760867dd4f4e6781add50e4fce01ed). API/schema1 is authoritative. The portal's [typed protocol foundation](../src/RealmPortal.Native/Trade/NativeTradeProtocol.cs) follows it; the native marketplace consumer remains unavailable. A ready module alone does not activate [portal Trade](TRADE.md).

This supersedes earlier missing-module assessments and illustrative proposals, retained as [history](HISTORY.md). Server code belongs to its separate repository.

## Scope and commands

```text
portaltrade capabilities --realm REALM_ID --auth-domain AUTH_DOMAIN --environment ENVIRONMENT
```

Record the returned physical `storage_id`. Subsequent calls require `--storage-id STORAGE_ID` and retain the original SOAP principal. Physical storage, auth domain, environment and realm bind the operation. There is no `--format json` switch.

API1 advertises item, gold and whole-character custody, `new_reserves`, a money cap and readiness. It supports neither partial stacks nor mail delivery. An incompatible API/scope/capability response or inactive realm must not enable an action.

Every command carries the scope flags above. These are integration contracts, not instructions to execute on arbitrary live assets.

| Verb | Operation fields |
|---|---|
| `preview` | `--kind`, `--source-account`, `--source-character`; item `--page` or exact `--item` |
| `reserve` | `--request-id`, kind/source, preview `--source-birth` and `--revision`; item GUID/full-stack quantity or gold quantity |
| `commit` | `--request-id`, `--escrow-id`, current escrow `--revision`, `--receiver-account`; item/gold also receiver character and birth |
| `return` | `--request-id`, `--escrow-id`, current escrow `--revision` |
| `status` | Original `--request-id` |
| `cancel` | New `--request-id`, original `--target-request-id` |

Reserve uses the preview revision. Commit/return use the **current escrow revision**. Preserve birth and exact instance identity. Do not replace custody with a new template item. Whole-character commit has no receiver-character argument.

## Durable outcome and activation

Transport success, `accepted`, `durable=false`, `unknown`, waiting/applying/finalizing and `NOT_FOUND` are not completion or refund evidence. Completion requires a durable correlated operation, matching action/effect and receipt. After a lost reply inspect the original request in the same scope; never send a new effect or release a SHARD hold on uncertainty.

The remaining consumer must persist scope/principal, preview and escrow revisions, admission/custody evidence, request correlation and reconciliation before real listings are enabled. Native acceptance must cover human login/logout/save/cache boundaries, restarts, exact item state, capacities, original-account return and races. Portal SQL/Dummy tests do not certify these effects.

Account merge additionally needs account-wide freeze and permanent source-account retirement, with independent consent by both accounts. Marketplace character custody does not prove that contract. See [account movements](ACCOUNT-MOVEMENTS.md).
