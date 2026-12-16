# RealmPortal Web image

The public Blazor UI. The portal account is the WotLK account; this image never connects directly to SQL or SOAP. It calls the private Functions API over HTTP.

- Entry: dotnet /app/RealmPortal.Web.dll; internal HTTP port 8080; UID/GID 1654.
- Required backend options: Backend__Mode=Http, Backend__BaseUrl=http://functions:8080/api/, Backend__ServiceKey matching Functions BackendServiceKey.
- Portal__Native=true selects native UI expectations. Backend mode is configured independently on Functions.
- Security__SecureCookies=true for the public HTTPS deployment. Configure Security__ReverseProxy with the actual trusted proxy IP; do not trust arbitrary forwarded headers.
- Persist DataProtectionPath=/home/app/keys, owner 1654. Optional Media__Root=/app/media/client is a read-only operator media pack.
- /health is liveness; /health/ready also checks Functions. Public routes include /, /login, /register, /armory and /status; administrator entry is /admin/login.
- Normal output goes to container logs. Do not put SQL/provider secrets in Web configuration.

Full instructions: docs/INSTALLATION.md, docs/CONFIGURATION.md and docs/OPERATIONS.md in this directory. The image includes license/third-party notices and public configuration templates. OCI image labels contain version and source revision.

Signed-in `/store` provides the native Store and `/admin/store` its scoped AH-style catalog, ordered price/inclusion rules and FF/manual item-set controls. Web uses typed Functions HTTP contracts; it needs no native SQL credentials. See docs/STORE.md.

Store admin and player views share compact AH lists and on-demand item tooltips. Catalogs show only the automatic rule-defined offer; source review and per-item pricing are not prerequisites. Item detail navigation remains available.
