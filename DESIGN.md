---
name: RealmPortal — Dalaran tervjavaslat
description: A megvalósított helyi HTML-demó vizuális rendszere; nem elfogadott termékdesign.
colors:
  plum-action: "#654586"
  paper-bg: "#f5f2f8"
  white-surface: "#fff"
  plum-nav: "#2b203e"
  nav-white: "#f9f4ff"
  nav-lilac: "#d1c5df"
  plum-ink: "#2c2238"
  muted-plum: "#675c72"
  lilac-line: "#d8d0e0"
  lilac-soft: "#ece5f3"
  shard-gold: "#86621e"
  shard-tint: "#faf0d7"
typography:
  headline:
    fontFamily: "'Segoe UI', system-ui, sans-serif"
    fontSize: "28px"
    fontWeight: 600
    lineHeight: 1.2
    letterSpacing: "-.02em"
  title:
    fontFamily: "'Segoe UI', system-ui, sans-serif"
    fontSize: "17px"
    fontWeight: 600
    lineHeight: 1.5
  body:
    fontFamily: "'Segoe UI', system-ui, sans-serif"
    fontSize: "14px"
    fontWeight: 400
    lineHeight: 1.5
  label:
    fontFamily: "'Segoe UI', system-ui, sans-serif"
    fontSize: "12px"
    fontWeight: 400
    lineHeight: 1.5
  control:
    fontFamily: "'Segoe UI', system-ui, sans-serif"
    fontSize: "14px"
    fontWeight: 400
    lineHeight: 1.4
  balance:
    fontFamily: "'Segoe UI', system-ui, sans-serif"
    fontSize: "38px"
    fontWeight: 400
    lineHeight: 1.2
    letterSpacing: "-.025em"
  brand:
    fontFamily: "Georgia, serif"
    fontSize: "23px"
    fontWeight: 400
    lineHeight: 1.3
rounded:
  shell: "14px"
  panel: "12px"
  character-level: "10px"
  fieldset: "8px"
  control: "7px"
  chip: "6px"
  tag: "5px"
spacing:
  small: "8px"
  field: "12px"
  form: "16px"
  panel-gap: "20px"
  panel-inset: "22px"
  page-inset: "26px"
components:
  button-primary:
    backgroundColor: "{colors.plum-action}"
    textColor: "{colors.white-surface}"
    typography: "{typography.control}"
    rounded: "{rounded.control}"
    padding: "9px 12px"
  button-secondary:
    backgroundColor: "{colors.white-surface}"
    textColor: "{colors.plum-ink}"
    typography: "{typography.control}"
    rounded: "{rounded.control}"
    padding: "9px 12px"
  input:
    backgroundColor: "{colors.white-surface}"
    textColor: "{colors.plum-ink}"
    typography: "{typography.control}"
    rounded: "{rounded.control}"
    padding: "9px 12px"
  select:
    backgroundColor: "{colors.white-surface}"
    textColor: "{colors.plum-ink}"
    typography: "{typography.control}"
    rounded: "{rounded.control}"
    padding: "9px 12px"
  nav-button:
    backgroundColor: "transparent"
    textColor: "{colors.nav-lilac}"
    typography: "{typography.control}"
    rounded: "{rounded.control}"
    padding: "11px 12px"
  shard-tag:
    backgroundColor: "{colors.shard-tint}"
    textColor: "{colors.shard-gold}"
    typography: "{typography.label}"
    rounded: "{rounded.tag}"
    padding: "4px 8px"
  reward-card:
    backgroundColor: "{colors.white-surface}"
    textColor: "{colors.plum-ink}"
    rounded: "{rounded.panel}"
    padding: "22px"
  character-row:
    textColor: "{colors.plum-ink}"
    typography: "{typography.body}"
    padding: "16px 0"
---

# Design System: RealmPortal tervjavaslat

## Overview

**Creative North Star: "Dalaran szolgáltatási központ"**

Tervjavaslat és a helyi, kattintható HTML-demó megfigyelt megjelenésének leírása. Nem elfogadott végleges termékarculat és nem megvalósított Blazor alkalmazás. A leírt tokenek ezen a prototípuson belül irányadók.

A briefből átvett vezérkép a Dalaran szolgáltatási központ: világos munkafelület, szilvalila navigáció és műveletek, arany SHARD-jelölés. A felület feladatvégzésre készült (Operate); a jutalomállapot és a következő művelet a fő tájékozódási pont. A két alternatíva a szerkezetet is módosítja.

**Key Characteristics:**

- Dalaran az alapértelmezett; Icecrown és Chronicle választható.
- Rendszerbetűs, magyar kezelőfelület; visszafogott Georgia szójel a Dalaran/Icecrown márkanévnél.
- Lapos, körvonalakkal és tónusokkal elválasztott felületek.
- Kódalapú vázlat; generált kép és raszteres illusztráció nélkül.

Forrás: a `realmportal-dalaran.html` scoped `#realmportal-plan` felülete, a `surface-brief.md`, valamint a `.impeccable/review/desktop.png`, `mobile.png` és `admin-mobile.png` ellenőrző képek. A képek a Dalaran játékosnézetet és mobiladmin felületet mutatják; a többi nézet és sablon itt kódból dokumentált. A kreatív elnevezés a rögzített briefet követi, új arculati elfogadást nem jelent.

## Colors

A Dalaran palettája törtfehér munkafelületre és sötétlila navigációra épül.

- **Primary:** `plum-action` az elsődleges művelet; `shard-gold` és `shard-tint` az egyenleg és a napi SHARD címkéje.
- **Neutral:** `paper-bg` a munkaterület; `white-surface` a kártya és az űrlap; `plum-ink` a fő szöveg; `muted-plum` a kiegészítő szöveg.
- **Navigation:** `plum-nav`, `nav-white`, `nav-lilac`; az aktív/hover navigációs tónus `#ffffff18`.
- **Structure:** `lilac-line` a körvonal, `lilac-soft` a másodlagos hover és a karakterszint háttere.

| Sablon | Munkafelület / navigáció | Művelet / szöveg | SHARD |
|---|---|---|---|
| Dalaran | a frontmatter alapértékei | a frontmatter alapértékei | a frontmatter alapértékei |
| Icecrown | `#152335` / `#101b2a` | `#b9daf7` / `#f0f5fb` | `#d9c18c` |
| Chronicle | `#fff` / `#f0f1f3` | `#305b75` / `#202d39` | `#725817` |

Az alternatívák teljes CSS-változó felülírása a sidecar `extensions.themes` mezőjében található. A demó felső jelzése és külső előnézeti vezérlői a befogadó `--muted-foreground` színét öröklik, `#8f8799` tartalékkal; ez nem a belső olvasható törzsszöveg tokenje.

## Typography

**Body / Control:** Segoe UI, system-ui, sans-serif. A navigáció és az űrlapok ugyanazt a rendszerbetűt használják. A Dalaran és Icecrown realm-szójel Georgia; Chronicle ezt rendszerbetűre cseréli (19 px, 500, 1.3).

- **Headline:** a főcím a frontmatter `headline` szerepe; mobilon 24 px.
- **Title / Subheading:** szakaszcím 17 px/600; belső állapotcím 16 px/600.
- **Body / Label:** 14 px törzsszöveg; 12 px címke és kiegészítő sor; a lábléc 11 px.
- **Balance:** a 38 px-es összeg tabuláris számjegyekkel jelenik meg; a SHARD egység 14 px, .03em betűközzel.
- **Brand:** mobilon 21 px; a márka alcíme rendszerbetűs, 12 px.

## Layout

- **Dalaran:** 196 px bal oldali navigáció és rugalmas munkaterület. Fehér felső sávban realm- és sablonválasztó; a jutalom/egyenleg két oszlopa 1.35:1 arányú.
- **Icecrown:** sötét paletta, felső vízszintes navigáció, egyetlen külső oszlop; a jutalom/egyenleg aránya 1.6:1.
- **Chronicle:** világos, tömör felső navigáció; egymás alatti jutalom és vízszintes egyenlegsor, kártyakeret helyett alsó elválasztóval. A karakterek jegyzéksorokként maradnak olvashatók.
- **Közös:** a főtartalom felső/belső távolsága 28 px / 26 px; a jutalomkártyák között 20 px; a pénztárca/admin két egyenlő oszlopa között 30 px.
- **760 px-nél vagy alatta:** egyoszlopos külső szerkezet és tartalom, tördelődő navigáció, 16 px oldalsó főtartalmi távolság. A karakter sor törik, a művelet a név alá kerül; a fiókfelirat és oldalsó mottó eltűnik. Az előnézeti vezérlők teljes szélességűek.

## Elevation & Depth

Nincs `box-shadow`. A mélységet a navigáció sötét tónusa, a felületek és az 1 px-es elválasztóvonalak adják. Nincs raszteres háttér vagy illusztráció; az ikonhelyek dekoratívak.

A gombokon 160 ms `ease` színátmenet van; csökkentett mozgás beállításnál ez kikapcsol. Nincs külön betöltési vagy belépési animáció.

## Shapes

Lágy, de visszafogott sarkok: a külső keret 14 px, a Dalaran/Icecrown kártya 12 px, a vezérlő 7 px. A SHARD-címke 5 px, a szolgáltatási jelölők 6 px, a szintjelző 10 px sugarú. A Chronicle jutalom- és egyenlegsávja 0 px sarkot használ. A külső keret levágja a túlnyúló tartalmat.

## Components

- **Buttons:** 44 px minimális magasság, 9 × 12 px belső tér. A másodlagos hover lágy tónusú; az elsődleges a saját színét tartja és .92 fényességet kap. Tiltott állapotban .65 átlátszatlanság; külön egyedi pressed állapot nincs.
- **Inputs / Selects:** natív, címkézett mezők; az olvasási mező háttérszíne a munkafelületé. A rádió 17 × 17 px, de a címkézett sora minimum 44 px. A pénztárca érvénytelen mennyisége szöveges `role="alert"` választ kap.
- **Navigation:** szöveges gombok, aktuális nézetnél `aria-current="page"`; a váltás a demó nézeteit mutatja/elrejti.
- **Cards / Ledger rows:** a jutalom szöveges jogosultsági és átvételi állapotot különít el; a karaktersor szintet, nevet, státuszt és szolgáltatási belépőt tartalmaz.
- **SHARD chip:** tömör, nem interaktív címke. Az egyenleg olvasható száma a fő pénzügyi tájékozódási pont.
- **Focus / Feedback:** a gombok, mezők és választók 3 px-es arany `focus-visible` körvonalat kapnak, 3 px eltolással. Az eredménymezők `role="status"` régiók; a dekoratív ikonok `aria-hidden="true"` jelölésűek.

A pénztárca, a napi jutalom és a szerkeszthető realm/host/port kizárólag helyi mintaállapotot szemléltetnek. A Dummy helyi egyenleg-előnézet, a PayPal folyamatszöveg; a kapcsolatpróba mintaeredmény. Nincs valódi fizetés, SOAP-hívás, konfigurációmentés vagy játékadat-módosítás. A dokumentum a megfigyelt hozzáférhetőségi megoldásokat rögzíti, nem teljes WCAG- vagy képernyőolvasó-tanúsítás.

## Do's and Don'ts

### Do:

- **Do** tartsd meg a Dalaran lila műveletszínét és az arany SHARD-hierarchiát.
- **Do** válts valódi elrendezést a sablonválasztóval, és 760 px-nél vagy alatta törd egy oszlopba a munkafelületet.
- **Do** őrizd meg a minimum 44 px-es kezelőfelületet, a 3 px-es látható fókuszt és a szöveges állapotjelzést.
- **Do** jelöld a helyi demóműveleteket és a mintaadatokat egyértelműen.

### Don't:

- **Don't** adj árnyékot vagy képi díszletet a megfigyelt lapos rendszerhez.
- **Don't** használd az aranyat általános elsődleges gombszínként; a gombok a sablon műveletszínét követik.
- **Don't** kezeld a fizetési, jutalom- vagy SOAP-előnézetet valódi integráció vagy éles jóváírás bizonyítékaként.
- **Don't** állítsd a javaslatról, hogy elfogadott termékdesign vagy teljesen auditált akadálymentes felület.
