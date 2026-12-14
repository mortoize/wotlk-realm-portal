# RealmPortal

Self-hosted WotLK portal. Read docs/plan before changing behavior. This repository is only the Web and dummy Functions; never edit, call, or deploy AzerothCore or its modules as part of this skeleton.

- Work on feature/ or fix/ branches. The repository main branch is the integration branch.
- User acceptance is required before integration and versioned Release; acceptance also authorizes the following normal merge/release workflow. No upstream PRs without an explicit request.
- On Mortoize's workstation D:/WotLK/DEVELOPMENT_RULES.md is the common release policy.
- Portal identity is the WotLK account. Do not introduce a separate web password or linked parent identity.
- Web uses typed backend contracts. Only Functions will eventually access SOAP/SQL. The current backend is strictly dummy.
- The Web always calls Functions over HTTP, including in development and demo login. Never add an in-process dummy fallback or a Web reference to RealmPortal.Dummy. Public status and readiness must reflect backend availability.
- Keep admin routes, layout, authorization and data separate. Never send admin settings to player sessions.
- No mandatory Azure, Service Bus, database, external media CDN or third container.
- Never describe demo authentication, in-memory state, payment simulation or fake receipts as production integration.

- UI strings belong in Localization JSON catalogs; hu is default, en fallback. Never translate internal IDs or invent localized WoW proper names; keep English game names until verified locale data exists. New locales should need a JSON-only PR.
- Armory projections are public and omit account, gold, bank, inventory and credentials. Client media stays in ignored media/client and never in public source/assets.
