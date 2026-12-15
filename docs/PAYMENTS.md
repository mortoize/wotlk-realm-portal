# Payment első kör

A Native portál a saját EF/MySQL-adatbázisában tárolja a csomagokat, rendeléseket, fizetési események lenyomatait, walletet és egyszeri credit ledgert. A játék adatbázisában nincs payment tábla. Migráció: `20261215063031_CharacterPoliciesPayments`; a runtime SQL-azonosító továbbra is csak CRUD-jogot igényel, migrációt az üzemeltető alkalmaz.

## Beállítás

A Functions `Payments:PublicBaseUrl` értéke a portál publikus HTTPS originje (például `https://wotlk.ovinet.hu`); Compose-ban `PORTAL_PUBLIC_BASE_URL`. Fejlesztéshez HTTP csak loopback címen fogadható el. A visszatérési URL-t a backend állítja össze, nem a böngésző küldi.

Az Admin → Fizetési módok alatt választható EUR, HUF vagy USD, és külön SHARD-csomagok adhatók meg. Pénznemváltáskor nincs automatikus árfolyamváltás. A már létrejött rendelés megőrzi az összegét, pénznemét és SHARD-mennyiségét. Nincs automatikusan vásárolható valódi csomag.

- Dummy: tetszőleges pozitív egész SHARD, nincs külső vásárlás, fizetési adat vagy csomagigény. Az eredmény tesztként jelölt.
- PayPal: hivatalos **PayPalServerSDK 2.4.0**, Orders v2 Create/Get/Capture. Client ID + secret + Webhook ID szükséges; külön Sandbox/Live mód. A webhook aláírását a PayPal hivatalos verify-webhook-signature végpontján ellenőrizzük; a beérkező cert URL-t a portál nem tölti le.
- Stripe: hivatalos **Stripe.net 53.2.1**, hosted Checkout, szerveroldali Session ellenőrzés és aláírt webhook. Secret API key (`sk_test_`/`sk_live_`, illetve korlátozott `rk_`) + külön `whsec_` webhooksecret szükséges; a kulcs környezetének egyeznie kell.

A titkok titkosított saját SQL-tárolóban vannak. Üres mező megtart, új érték cserél, explicit törlés töröl. Titok nem szerepel snapshotban, HTML-ben vagy nyilvános payment-válaszban. Függő rendeléshez az eredeti merchant/környezet szükséges; merchantváltás előtt ezeket rendezni kell.

## Webhookok és visszatérés

Publikus POST végpontok: `/payments/webhook/paypal` és `/payments/webhook/stripe`. Csak a Web fogad publikus HTTP-t, belső kulccsal továbbítja a pontos törzset és az engedélyezett aláírásfejléceket a Functionsnek. A játékos munkamenete nem webhookhitelesítés.

PayPal események: `CHECKOUT.ORDER.APPROVED`, `PAYMENT.CAPTURE.COMPLETED`, `PAYMENT.CAPTURE.REFUNDED`, `CUSTOMER.DISPUTE.CREATED`. Stripe snapshot események: `checkout.session.completed`, `checkout.session.async_payment_succeeded`, `charge.refunded`, `charge.dispute.created`.

A `/wallet/return` egy semleges visszatérési oldal; innen a felhasználó a saját walletjére lép. Ez a Strict SameSite cookie mellett is működik. A visszatérési query semmilyen összeget nem ír jóvá: a Functions újra ellenőrzi a provider rendelését, azonosítóját, összegét, pénznemét és környezetét. A PayPal capture előtt a portálrendelés kapcsolatát is ellenőrzi.

Azonos kérés újraküldése ugyanazt a rendelést folytatja; eltérő tartalom ugyanazzal az ID-val 409. Külső létrehozás bizonytalan eredményénél ugyanaz a provider idempotency key marad. Webhook/visszatérés versenyében a jóváírás egy MySQL-tranzakció és egyedi ledger/tranzakciókulcs révén egyszer történik.

HUF ár egész forint; EUR/USD két tizedes. A Stripe HUF charge két tizedesű egységét az adapter külön kezeli, így 1500 HUF → 150000 Stripe unit. A Stripe nyolcjegyű összegkorlátját még a rendelés lefoglalása előtt ellenőrizzük.

## Első kör korlátai

Refund/dispute `review` állapotba teszi a rendelést és foglalttá a wallet teljes egyenlegét; nincs automatikus visszaterhelés, refund-indítás vagy admin feloldási folyamat. A fizetős játékosszolgáltatások Native teljesítése külön következő fejlesztés, továbbra is tiltott. A Dummy jóváírás nem igazolja a külső szolgáltatónál végzett sandbox/Live vásárlást. Ehhez saját merchantkulcsok és valódi provideroldali teszt szükséges; ilyen kulcsot a repository nem tartalmaz.

SDK licencek: `src/RealmPortal.Native/licenses/PayPalServerSDK.LICENSE.txt` és `Stripe.net.MIT.txt`, a publikált Functions csomagban is. [PayPal SDK](https://github.com/paypal/PayPal-Dotnet-Server-SDK), [Stripe Checkout](https://docs.stripe.com/checkout/quickstart?lang=dotnet), [Stripe webhookok](https://docs.stripe.com/webhooks?lang=dotnet).

Stripe ellenőrzéskor a Session mellett a kibontott `payment_intent.latest_charge` is ellenőrzött (azonosság, környezet, metadata, currency, captured amount). Már visszatérített, részben visszatérített vagy vitatott Charge első ellenőrzéskor sem írható jóvá, `review` lesz. Adaptive Pricing kikapcsolt, így az admin által megadott currency marad a checkout alapja. Forrás: [Stripe Charge](https://docs.stripe.com/api/charges/object?lang=dotnet), [Session lekérés](https://docs.stripe.com/api/checkout/sessions/retrieve?lang=dotnet).

Létrehozás közbeni megszakadás után a rendelés előzményeinek állapotellenőrzése is folytatja a már mentett rendelést, ugyanazzal a provider idempotency key-jel és befagyasztott adatokkal. A Dummy kötés és credit közötti megszakadás is egyszeri jóváírással folytatható; böngésző-újratöltés miatt nem kell új vásárlást indítani.

A Functions-csomag az SDK-k új tranzitív függőségeinek licenceit is tartalmazza: APIMatic.Core (MIT), Newtonsoft.Json (MIT), Polly (BSD-3-Clause). A Polly szöveg a NuGet-csomagban megjelölt c27faf89ef459fd9a8e0131ae1d4cd835ca4f31d commitból származik.
