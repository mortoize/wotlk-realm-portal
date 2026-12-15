# Üdvözlőoldal és csatlakozási útmutató

Az admin az **Arculat → Üdvözlőoldal és csatlakozás** részen állítja a megjelenítést, a kliensverziót, a nyilvános játék-auth hostnevet/IP-címet és a nyelvenkénti üdvözlőüzenetet. A szöveg egyszerű szövegként jelenik meg; HTML nem fut. A nyelv a portál dropdownjából automatikusan vált. Hiányzó üzenetnél az angol, utána a magyar változat, végül a felület alapüzenete látható.

A főoldal három lépést mutat: a megfelelő WotLK kliens előkészítése; a Data/<nyelv>/realmlist.wtf set realmlist sorának beállítása; belépés a közös WotLK/portál accounttal. A realmlist sor másolható, sikertelen vágólap-elérésnél kézzel kijelölhető. Üres címnél az oldal nem talál ki auth hostot. A beállítás kikapcsolása után a főoldali cím és navigáció megmarad.

Native módban a hetedik EF migráció, 20261215153522_WelcomePage egy nullable longtext WelcomeJson oszlopot ad kizárólag a saját portal_configuration táblához. A meglévő adatok nem változnak; a futó adatfelhasználó számára CRUD jog elegendő, a migrációt külön operátori DDL-kapcsolat futtatja. Dummy módban a beállítás a többi mintaadattal együtt memóriabeli.

A nyilvános runtime csak az üdvözlőoldal publikus adatait kapja meg. A SOAP/SQL-címek és credentialök továbbra kizárólag privát konfigurációk. A realmlist címét ezért explicit kell megadni: nem következtetünk a webes vagy SOAP-címből.

A nyelvváltás statikus bejelentkezési/regisztrációs oldalakon is működik a [Blazor JS initializer](https://learn.microsoft.com/en-us/aspnet/core/blazor/javascript-interoperability/static-server-rendering?view=aspnetcore-10.0) útvonalán. Az antiforgery POST és a nyelvi cookie megmarad, a return URL közvetlenül küldéskor az aktuális pathname/query; e-mail-token fragmentet nem továbbítunk a nyelvváltáshoz.
