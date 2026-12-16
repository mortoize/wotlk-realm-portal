# Monster: két portálkonténer a meglévő WotLK stack-ben

Az overlay a meglévő `/root/wotlk/docker-compose.yaml` `wotlk` projektjébe való, a már létező external `wotlk` hálózattal. A két új IPv4 `.20/.21`, IPv6 `::20/::21` címet előbb az aktuális hálózati inventoryval kell ellenőrizni. A native services, IP-k, source/image lockok és kliensadatok nem változnak.

A Functions külön, csak a szükséges natív táblákra SELECT és regisztrációhoz account/realmcharacters INSERT joggal rendelkező SQL-felhasználót használ. A jelszó és belső service key root által előkészített JSON-fájlba kerül: `local/secrets/portal-functions.json` (owner 10001, mode 0600), illetve `portal-web.json` (owner 1654, mode 0600). Ezek Gitbe nem kerülhetnek. Native options: `Portal.Mode=Native`, `Native.ConnectionString`, `AuthDomainId`, `AuthDatabase`, `DbcRoot=/data/dbc`, `MinimumGmLevel=1`, `RegistrationEnabled`, realmenként `Id/CharacterDatabase/WorldDatabase/Host/Port/Enabled`. A Functions közös `BackendServiceKey` értéke egyezzen a Web `Backend.ServiceKey` értékével.

Web config: `Backend.Mode=Http`, `Backend.BaseUrl=http://portal-functions:8080/api/`, `Portal.Native=true`, `Security.SecureCookies=true`, `Security.ReverseProxy=172.20.6.1`. A key-directory owner 1654; a kliensmédia opcionális, read-only és üresen is működőképes. Az nginx HTTPS vhost közvetlenül a meglévő bridge-hálózat Web IP-jére proxyz; új proxykonténer vagy Docker-hálózat nem kell. A HTTP vhost csak ACME-challenge-et és HTTPS átirányítást ad. Tanúsítvány és kulcs a meglévő Certbot könyvtárban marad.

Indítás előtt teljes konténer-/hálózat-/konfiguráció-inventory és mentett Compose készül. A két registry-image immutable tagjét/digestjét külön `portal.images.lock.json` rögzíti; a korábbi natív `images.lock.json` érintetlen marad. A `latest` alias külön kifejezett választás; RC publikálása nem módosítja automatikusan. A külön `local/portal.images.env` fájlban csak image-címek szerepelnek; az eredeti `.env` nem változik. A mellékelt `portal.sh` célzottan ezt az overlayt kezeli, a meglévő `docker.sh` változatlan marad.

```sh
./portal.sh config
./portal.sh pull
./portal.sh up
./portal.sh status
```

A helper teljes parancsalapja: `docker compose --project-name wotlk --env-file .env --env-file local/portal.images.env -f docker-compose.yaml -f compose.portal.yaml`. Az `up` csak `up -d --no-deps --wait portal-functions portal-web`, a `pull` csak a két új service-re vonatkozik. A titkos JSON-ok szerkezete a natív dokumentációban szerepel; tartalmuk nem része a compose config kimenetének. Visszaállításkor az image-env korábbi ellenőrzött digestjei után ugyanez a célzott up használható. Natív szolgáltatást leállítani ehhez nem kell.


Tilos általános `docker.sh up`, teljes stack-up/down, importerfuttatás vagy natív service-restart e bővítés mellékhatásaként. A telepítés után mindkét új konténer `com.docker.compose.project=wotlk` címkéjét, IP-jét, readinessét és az eredeti konténerek/hálózat/configok azonosságát ellenőrizni kell. A külön `portal.sh` tölti be az overlayt, a korábbi natív helper és indítási sorrend megőrzésével.

A nyitott regisztráció valódi játékaccountot készít. A teszt ideiglenes accountjai külön azonosítottak, meglévő account/karakter nem módosítható. A felhasználó által kért admin-karaktermódosítások típusos, előnézett és naplózott SOAP-útvonalon futnak. A Store egyedi itemeket és FF-ből importált/kézi szetteket is kezel, konfigurálható kínálati és árszabályokkal; engedélyezéséhez ellenőrzött katalógus és valódi adminárazás kell. A Trade és profession/recipe portálteljesítés külön feladat. A payment wallet/ledger, játékos-szolgáltatásrendelések és az admin beállításai már a meglévő MySQL külön `realmportal` adatbázisában, EF Core DAL-lal élnek; a `/data/portal` a régi importforrás kompatibilitási útvonala. A titkokhoz külön `Native.SecretsKey` szükséges. Részletek: [natív admin](../../docs/NATIVE-ADMINISTRATION.md).

A portal domain certbot deploy hookja a `renew-portal-certificate.sh`; csak a saját `wotlk.ovinet.hu` certificate lineage megújítása után teszteli és tölti újra az nginxet. Más tanúsítványhoz nem nyúl. A két `.sh` helper Gitben is futtatható.

## TOTP/mail csomag telepítési előfeltételei

A `/data/wotlk/portal/security` könyvtár legyen tartós, 10001:10001 tulajdonú és 0700 jogú (`install -d -o 10001 -g 10001 -m 0700 /data/wotlk/portal/security`). A bind mount a Functions `/data/portal-security` könyvtárára mutat. Az eredeti `Native.SecretsKey` és `Native.TotpMasterSecret` megtartandó; utóbbit az auth `secret_digest` hashével ellenőrizzük. A runtime natív usernek a [kézi SQL-példa](../sql/portal-security-grants.example.sql) célzott account UPDATE jogai is szükségesek, `account_access` írási jog nélkül. A saját DB migrációja és a `/setup` tulajdonosi varázsló az [accountbiztonsági leírásban](../../docs/SECURITY-SETUP.md) szerepel. A két új útvonalhoz nem kell külön konténer vagy hálózat. A forrásfrissítés nem végez automatikus éles telepítést.
