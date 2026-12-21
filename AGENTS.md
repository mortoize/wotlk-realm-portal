# RealmPortal

Self-hosted WotLK portal. Read docs/plan before changing behavior. This repository owns the Web and Functions. Native foundations may read the existing WotLK SQL and register game accounts; never edit or rebuild AzerothCore/modules as part of portal work.

- Work on feature/ or fix/ branches. The repository main branch is the integration branch.
- User acceptance is required before integration and versioned Release; acceptance also authorizes the following normal merge/release workflow. Upstream PRs and upstream writes are forbidden.
- On Mortoize's workstation D:/WotLK/DEVELOPMENT_RULES.md is the common release policy.
- Portal identity is the WotLK account. Do not introduce a separate web password or linked parent identity.
- Web uses typed backend contracts. Only Functions accesses SOAP/SQL. Keep dummy and native modes explicit; never fabricate dummy business state for a native account. Native mutations outside registration require a typed implementation and explicit task authorization; the current user request authorizes the planned admin functions, audited and scoped to the current GM.
- The Web always calls Functions over HTTP, including in development and demo login. Never add an in-process dummy fallback or a Web reference to RealmPortal.Dummy. Public status and readiness must reflect backend availability.
- Keep admin routes, layout, authorization and data separate. Never send admin settings to player sessions.
- No mandatory Azure, Service Bus, external media CDN or third portal container. Native mode uses the existing WotLK MySQL in its original stack/network.
- Never describe demo authentication, in-memory state, payment simulation or fake receipts as production integration.

- UI strings belong in Localization JSON catalogs; hu is default, en fallback. WoW terminology stays English, including class/race/spec and item/spell/profession names, skill/stat names, equipment slots, rarity, sockets, BoP/BoE/binding text. This ban applies even when a translated game term exists in a locale source. Translate portal UI instructions, not game data. The HU glossary is enforced by scripts/check-locales.mjs; game-data components render canonical names directly. New locales should need a JSON-only PR.
- Armory projections are public and omit account, gold, bank, inventory and credentials. Client media stays in ignored media/client and never in public source/assets.
