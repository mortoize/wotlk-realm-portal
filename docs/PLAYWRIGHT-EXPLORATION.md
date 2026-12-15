# Kézzel indítható Playwright bejárás

A normál regressziótól külön fut. A bejárás a valódi adminmenüt kattintja, billentyűzetet és vissza/előre navigációt használ, ellenőrzi az oldalhoz tartozó vezérlőket, az asztali és mobil túlfutást, majd az Armory/item nézetet. Kivételt és HTTP 5xx választ gyűjt. Nem ment beállítást és nem hajt végre karakter- vagy fizetési műveletet.

```sh
npm ci
npx playwright install chromium
npm run explore:ui
```

Vagy `npm run explore` külön ablakban. Alapcím: `http://127.0.0.1:17810`. Natív tesztoldal PowerShellből:

```powershell
$env:PORTAL_EXPLORE_URL='https://wotlk.ovinet.hu'
$env:PORTAL_EXPLORE_REQUIRE_MEDIA='true'
npm run explore
```

Jelentkezz be a megnyíló böngészőben, majd az Inspector **Resume** gombjával folytasd. A program nem exportál böngésző-sessiont vagy trace-t. Dummy oldalhoz `PORTAL_EXPLORE_DUMMY=true` használja a mintabelépést.

Automatizált, ideiglenes tesztaccounttal `PORTAL_EXPLORE_ACCOUNT`, `PORTAL_EXPLORE_PASSWORD`, opcionálisan `PORTAL_EXPLORE_TOTP`; `PORTAL_EXPLORE_HEADLESS=true`. A meglévő Chrome/Edge a `PLAYWRIGHT_CHANNEL=chrome` vagy `msedge` változóval választható.

Helyi forrásból a `PORTAL_EXPLORE_MANAGED=true` elindítja a Webet a 17812-es loopback porton; ehhez a Dummy Functionsnek a megszokott 17811-en futnia kell. A szokásos `npm test` nem indítja ezt az interaktív bejárást.

Jelentés: `artifacts/exploration/results.json`, képek: `artifacts/exploration/captures`, HTML: `npm run explore:report`. Ezek ignorált helyi munkafájlok. A bejárás nem teljes biztonsági vagy hozzáférhetőségi tanúsítás; a mentést és natív műveleteket a külön regressziók igazolják.

A natív regresszió külön `artifacts/native-playwright` kimeneti könyvtárat használ; a normál UI-tesztek és az explorer riportjait nem törli. A két natív operátori fixture-t használó futást továbbra is egymás után indítsd, mert közös az ideiglenes accountok takarítása.
