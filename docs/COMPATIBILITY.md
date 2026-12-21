# Compatibility and activation

[Project overview](../README.md) · [Documentation](README.md) · [Current scope](STATUS.md) · [Support](../SUPPORT.md)

RealmPortal is the two-container Web/Functions product. Native core/modules remain separate products. This matrix describes portal support and the verified integration baseline, not a promise that every deployed realm has a capability enabled.

| Area | Requirement or supported baseline | Activation/acceptance |
|---|---|---|
| Client/game | Original WotLK3.3.5a, build12340; configured AzerothCore auth and realm databases | Operator supplies compatible native images/data; the portal does not build the server |
| Web/Functions | .NET10, SDK pinned in `global.json`; Linux/amd64 release images | Two images from one Release, with matching source/version labels |
| Build tools | Node.js22+, Python3.11+, Docker Compose v2; Playwright Chromium for browser checks | Required for the relevant maintainer checks, not all on a runtime server |
| Own persistence | Existing MySQL8.4 with separate portal schema, EF Core DAL and configured server version | Apply the [current portal migration inventory](PORTAL-DATA.md#aktuális-migrációk); normal runtime migrations stay off |
| Identity/admin | Existing WotLK account, actual GM realm scope and configured native security | One identity; no separate web password or header-based Native impersonation |
| Character services | Existing typed SOAP commands, realm restrictions and persisted result checks | Feature settings and actual online/offline/native requirements must pass |
| FastForward | The supported module's Prepare/Apply catalog, request and receipt contract | Deployed capability and the selected level/gear/spec determine eligibility |
| Profession/recipes | Existing [profession API1](PROFESSION-EXECUTOR-CONTRACT.md) | Explicit portal opt-in; queued requests complete on next normal human login |
| Store | Matching world/DBC source projection and verified native mail receipt | Source freshness, catalog rules and explicit admin activation remain authoritative |
| Native Trade | Published mod-portal-trade API/schema1; [verified source and wire reference](TRADE-NATIVE-API.md) | Protocol foundation exists; the durable portal consumer and live acceptance remain gated |
| Account movements | Own persisted invitations and two independent account proofs | Native character movement consumer is pending; merge additionally needs account-wide source freeze/retirement |
| Warmane/restore | Discovery, intake/review and retained-deletion previews | Native create/restore and source Exporter Addon remain separate work |
| Mail/payments | Configured Microsoft365/Gmail/SMTP and Dummy/PayPal/Stripe adapters | Provider credentials, selected currency and real provider acceptance are separate from fixture success |
| Armory media | Matching native DBC metadata; optional operator-owned client media | Missing media must preserve textual gear; missing native Stats are not fabricated |
| Daily reward | Amount, timezone and claim policy settings | Native world-entry eligibility and actual daily credit processing remain pending |

Before enabling an integration, check the module and capability actually deployed on that realm, its API/schema, permissions and native receipt rules. A successful capabilities call is not a consumer settlement test. Native changes, schema updates and world restarts belong to the separate server maintenance workflow.

Public documentation is maintained in English, with a matching Hungarian README. UI locales are separate JSON catalogs; WoW class/race/spec/skill/stat/item/spell/profession names keep their canonical English spelling. See [Contributing](../CONTRIBUTING.md).
