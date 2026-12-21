# Implemented scope — 0.6.0-RC3

This accepted release updates repository presentation, operator documentation and release tooling. Application behavior, the own-schema migration inventory and native activation gates are inherited from the published 0.6.0-RC2 baseline. Exact source, integrated CI and image/package evidence are recorded in the Release assets.

[Account movements](ACCOUNT-MOVEMENTS.md) adds real participant-only invitations and two independent account approvals, one additional own EF table/migration and explicit Dummy execution. Native movement/retirement execution remains gated pending the actual Trade consumer adapter and the separate account-wide native contract.

The published RC2 baseline integrates accepted account-movement work from PR16 on top of RC1, with preserved history. It contains two self-hosted images and sixteen portal EF migrations, including thirty-one own tables plus EF history. Runtime migration settings remain off on an existing installation. RC3 adds no migration or native server code/image/schema/configuration change.

| Area | Implemented | Remaining activation/development |
| --- | --- | --- |
| Foundation, identity, UI | WotLK account identity, GM scope, profiles, five locales, three templates, SQL/SOAP adapters, EF/MySQL, Docker/Compose and operator docs | Full independently packaged template loader is separate from manifest/token validation |
| Security/mail | Shared enrolled TOTP, recovery export, setup, email verification/recovery, localized outbox and mail logs | Provider-specific live acceptance; cross game/portal OTP replay coordination is not implemented |
| Store/services | Rule-driven catalog, reference iLvl/Heroic/faction prices, sets, native service/FF/profession API1 adapters and receipt reconciliation | Operator realm opt-in and representative live game acceptance remain distinct from automated fixtures |
| Payments | Dummy, PayPal and Stripe adapters, packages/currency, verified provider events and once-only wallet credit | Merchant Sandbox/Live acceptance; refund/dispute administrative settlement and further selected providers |
| Daily reward | Amount, mode and timezone settings | Reliable native world-entry evidence and actual daily eligibility/credit processing |
| Recommended addons | Public own and maintained fork Stable/RC release assets, admin catalog and refresh | No source-client transfer addon is included |
| Trade | Typed API, EF custody/settlement/receipts, marketplace/admin controls, complete explicit Dummy scenarios and a protocol foundation checked against the deployed API1 module | Native asset movement remains gated pending the durable consumer adapter and live acceptance; command availability alone does not establish settlement |
| Warmane | Discovery, encrypted review-package receiver, section comparisons, player confirmation, explicit GM acceptance and global source reservation | Exporter Addon, stock-client interoperability, native importer and full end-to-end acceptance. Approval does not create a character or attest ownership |
| Deleted characters | Realm-scoped GM retained-deletion search and expiring previews | Loaded retention policy and verified native restore completion/concurrency flow |
| Account merge / character transfer | Private invitations, frozen previews, independent fresh proof and approval by both accounts, expiry/cancellation, own EF/MySQL and scoped audit; complete explicit Dummy simulation | Native character movement consumer adapter and live acceptance; account merge additionally requires the separate account-wide source freeze/retirement contract |

Current behavioral references: [Trade](TRADE.md), [migration evidence](MIGRATION-EVIDENCE.md), [deferred addon handoff](plan/TRANSFER-ADDON-HANDOFF.md), [lifecycle](CHARACTER-LIFECYCLE.md), [profession API1](PROFESSION-EXECUTOR-CONTRACT.md). Historical plans and verification reports retain their original dated observations; they do not override these implemented-scope statements.

Release verification and the exact source/image digests are recorded in the GitHub Release assets. A published module or successful generic SOAP response alone does not activate a native adapter. Inspect the module actually running on the selected realm and keep unsupported asset kinds unavailable.
