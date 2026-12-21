# RealmPortal Functions image

The private Azure Functions isolated host, self-hosted without Azure. It owns WotLK SQL/SOAP access, separate portal EF/MySQL persistence, native authentication, service receipts and the mail outbox worker. There is no Service Bus or third permanent portal worker.

- Work directory /home/site/wwwroot; internal HTTP port 8080; UID/GID 10001.
- BackendServiceKey must match Web Backend__ServiceKey and must not reach browsers.
- Portal__Mode=Dummy is explicitly synthetic/in-memory. Portal__Mode=Native uses existing WotLK accounts and the configured realm adapters.
- PortalData__Provider=MySql and a separate PortalData__ConnectionString are required for normal Native persistence. Native.ConnectionString is a different, limited WotLK SQL identity.
- Persist Security__StatePath (default example /home/site/portal-security), owner 10001, private directory 0700/key files 0600. Losing security.key loses access to encrypted portal security/installation data.
- Native.SecretsKey and an existing Native.TotpMasterSecret must be preserved; do not generate replacements for an existing installation.
- GET /api/v1/health is liveness. Other API calls require the internal service key, with a verified native session for protected operations. Do not publish this port to the Internet.

Maintenance inside a running container:

```sh
dotnet RealmPortal.Functions.dll --setup-token
dotnet RealmPortal.Functions.dll --migrate-portal
dotnet RealmPortal.Functions.dll --inspect-store-catalog 1
```

Setup-token output is a private local operator secret. Migration uses this process's portal connection; use a migration identity or pre-generated EF SQL for DDL. --recover-admin ACCOUNT resets that account's factor and is an explicit operator recovery action, not a routine startup step.

See docs/SECURITY-SETUP.md, docs/PORTAL-DATA.md, docs/CONFIGURATION.md and docs/OPERATIONS.md in this directory. OCI labels record source/version/license; image documentation contains no live secrets or game media.

Native Store requires matching DBC/source read permissions and the current own-schema migrations; see the authoritative inventory in docs/PORTAL-DATA.md, including Map.dbc for source types. The operator-only --refresh-store-catalog REALM EXPECTED_REVISION command refreshes the portal projection and preserves its activation state. Rules and item sets are stored separately from native game data. Its catalog stays inactive until configured and explicitly enabled. Ordered rules automatically determine eligibility and deterministic prices; unusable price references fall back to the required base price. Both catalog APIs exclude disallowed, unknown-source and unpriced index entries. Delivery uses existing SOAP and verifies persisted mail; uncertain delivery is not resent. See docs/STORE.md.


## Current compatibility and documentation

Native availability comes from Functions. The published native Trade module exists, but its portal consumer is inactive. Account merge still needs the separate permanent-retirement contract; Warmane creation and retained-deletion restore remain gated. Dummy mode is synthetic. Read [compatibility](../docs/COMPATIBILITY.md) before enabling services.

Both images contain current guides, original light/dark repository branding, licenses, public templates and `SUPPORT.md` under `/usr/share/doc/realmportal`. `IMAGE.md` is this file. Start with `docs/INSTALLATION.md`, `docs/CONFIGURATION.md`, `docs/PORTAL-DATA.md` and `docs/OPERATIONS.md` in that directory. OCI labels and embedded `VERSION` identify the source pair.

Repository links in this file are source-relative. Embedded readers should use the paths above because `IMAGE.md` lives at the documentation root in the image. Publication and deployment are separate actions.
