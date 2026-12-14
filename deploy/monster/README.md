# Monster: két portálkonténer a meglévő WotLK stack-ben

Az overlay a meglévő `/root/wotlk/docker-compose.yaml` `wotlk` projektjébe való, a már létező external `wotlk` hálózattal. A két új IPv4 `.20/.21`, IPv6 `::20/::21` címet előbb az aktuális hálózati inventoryval kell ellenőrizni. A native services, IP-k, source/image lockok és kliensadatok nem változnak.

A Functions külön, csak a szükséges natív táblákra SELECT és regisztrációhoz account/realmcharacters INSERT joggal rendelkező SQL-felhasználót használ. A jelszó és belső service key root által előkészített JSON-fájlba kerül: `local/secrets/portal-functions.json` (owner 10001, mode 0600), illetve `portal-web.json` (owner 1654, mode 0600). Ezek Gitbe nem kerülhetnek. Native options: `Portal.Mode=Native`, `Native.ConnectionString`, `AuthDomainId`, `AuthDatabase`, `DbcRoot=/data/dbc`, `MinimumGmLevel=1`, `RegistrationEnabled`, realmenként `Id/CharacterDatabase/WorldDatabase/Host/Port/Enabled`. A Functions közös `BackendServiceKey` értéke egyezzen a Web `Backend.ServiceKey` értékével.

Web config: `Backend.Mode=Http`, `Backend.BaseUrl=http://portal-functions:8080/api/`, `Portal.Native=true`, `Security.SecureCookies=true`, `Security.ReverseProxy=172.20.6.1`. A key-directory owner 1654; a kliensmédia opcionális, read-only és üresen is működőképes. Az nginx HTTPS vhost közvetlenül a meglévő bridge-hálózat Web IP-jére proxyz; új proxykonténer vagy Docker-hálózat nem kell. A HTTP vhost csak ACME-challenge-et és HTTPS átirányítást ad. Tanúsítvány és kulcs a meglévő Certbot könyvtárban marad.

Indítás előtt teljes konténer-/hálózat-/konfiguráció-inventory és mentett Compose készül. A két registry-image immutable tagjét/digestjét külön `portal.images.lock.json` rögzíti; a korábbi natív `images.lock.json` érintetlen marad. A gördülő `latest` alias csak ellenőrzött build publikálása után frissül. Az env-ben csak image-címek szerepelnek.

```sh
docker compose -p wotlk -f docker-compose.yaml -f compose.portal.yaml config --quiet
docker compose -p wotlk -f docker-compose.yaml -f compose.portal.yaml pull portal-functions portal-web
docker compose -p wotlk -f docker-compose.yaml -f compose.portal.yaml up -d --no-deps --wait portal-functions portal-web
```

Tilos általános `docker.sh up`, teljes stack-up/down, importerfuttatás vagy natív service-restart e bővítés mellékhatásaként. A telepítés után mindkét új konténer `com.docker.compose.project=wotlk` címkéjét, IP-jét, readinessét és az eredeti konténerek/hálózat/configok azonosságát ellenőrizni kell. Az üzemeltetési helper a külön overlayt is töltse be, a natív indítás eredeti sorrendjének megőrzésével.

A nyitott regisztráció valódi játékaccountot készít. A teszt ideiglenes accountjai külön azonosítottak, meglévő account/karakter nem módosítható. Natív Store/Trade/SHARD/karaktermódosítás ebben a körben még nincs engedélyezve.
