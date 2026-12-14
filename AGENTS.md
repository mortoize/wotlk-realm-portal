# RealmPortal

Self-hosted WotLK portal. Read docs/plan before changing behavior. This repository is only the Web and dummy Functions; never edit, call, or deploy AzerothCore or its modules as part of this skeleton.

- Work on feature/ or fix/ branches. The repository main branch is the integration branch.
- User acceptance is required before integration and versioned Release; acceptance also authorizes the following normal merge/release workflow. No upstream PRs without an explicit request.
- On Mortoize's workstation D:/WotLK/DEVELOPMENT_RULES.md is the common release policy.
- Portal identity is the WotLK account. Do not introduce a separate web password or linked parent identity.
- Web uses typed backend contracts. Only Functions will eventually access SOAP/SQL. The current backend is strictly dummy.
- Keep admin routes, layout, authorization and data separate. Never send admin settings to player sessions.
- No mandatory Azure, Service Bus, database, external media CDN or third container.
- Never describe demo authentication, in-memory state, payment simulation or fake receipts as production integration.
