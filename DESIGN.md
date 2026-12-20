---
name: "RealmPortal — Dalaran szolgáltatási központ"
description: "A megvalósított Blazor portál háromsablonos, lapos felületi rendszere."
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
  success-ink: "#27634c"
  success-tint: "#edf5f0"
  error-ink: "#9a343f"
  error-tint: "#fff0f1"
  info-ink: "#325772"
  epic-ink: "#752a9e"
  rare-ink: "#255a9c"
  uncommon-ink: "#26623c"
  legendary-ink: "#8b4b12"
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
    lineHeight: 1.4
  body:
    fontFamily: "'Segoe UI', system-ui, sans-serif"
    fontSize: "14px"
    fontWeight: 400
    lineHeight: 1.5
  label:
    fontFamily: "'Segoe UI', system-ui, sans-serif"
    fontSize: "13px"
    fontWeight: 400
    lineHeight: 1.5
  caption:
    fontFamily: "'Segoe UI', system-ui, sans-serif"
    fontSize: "12px"
    fontWeight: 400
    lineHeight: 1.5
  brand:
    fontFamily: "Georgia, serif"
    fontSize: "22px"
    fontWeight: 400
    lineHeight: 1.3
rounded:
  panel: "12px"
  character-level: "10px"
  control: "7px"
  chip: "6px"
  tag: "5px"
spacing:
  small: "8px"
  field: "12px"
  form: "16px"
  panel-gap: "24px"
  panel-inset: "22px"
  page-inset: "24px"
  mobile-inset: "16px"
components:
  button-primary:
    backgroundColor: "{colors.plum-action}"
    textColor: "{colors.white-surface}"
    rounded: "{rounded.control}"
    padding: "10px 12px"
  button-secondary:
    backgroundColor: "{colors.white-surface}"
    textColor: "{colors.plum-ink}"
    rounded: "{rounded.control}"
    padding: "10px 12px"
  input:
    backgroundColor: "{colors.white-surface}"
    textColor: "{colors.plum-ink}"
    rounded: "{rounded.control}"
    padding: "10px 12px"
  select:
    backgroundColor: "{colors.white-surface}"
    textColor: "{colors.plum-ink}"
    rounded: "{rounded.control}"
    padding: "10px 12px"
  nav-link:
    textColor: "{colors.nav-lilac}"
    rounded: "{rounded.chip}"
    padding: "10px 12px"
  shard-chip:
    backgroundColor: "{colors.shard-tint}"
    textColor: "{colors.shard-gold}"
    rounded: "{rounded.chip}"
    padding: "8px 11px"
  status-tag:
    backgroundColor: "{colors.lilac-soft}"
    textColor: "{colors.plum-ink}"
    rounded: "{rounded.tag}"
    padding: "4px 8px"
  panel:
    backgroundColor: "{colors.white-surface}"
    textColor: "{colors.plum-ink}"
    rounded: "{rounded.panel}"
    padding: "22px"
---

# Design System: RealmPortal

## Overview

**Creative North Star: "Dalaran szolgáltatási központ"**

A megvalósított Blazor felület feladatvégzésre készül (Operate): olvasható adatok, egyértelmű árak és állapotok, közvetlen műveletek. Dalaran a lila-arany alapnézet; Icecrown és Chronicle önálló elrendezési változat.

**Key Characteristics:**

- Rendszerbetű, szöveges navigáció, lapos felületek.
- SHARD-összegek és műveleti állapotok külön színjelöléssel.
- Magyar alapnyelv és négy további nyelv; a WoW-kifejezések angolok maradnak.
- Közös shell és lábléc, külön admin URL és elrendezés.

Forrás: [közös CSS](src/RealmPortal.Web/wwwroot/app.css), [shell](src/RealmPortal.Web/Components/Layout/AppFrame.razor). A tokeneket a helyben futó felület 1440/390 px-es computed stílusai ellenőrzik.

## Colors

A Dalaran frontmatter normatív palettája törtfehér munkafelületet, szilvalila műveletet és arany SHARD-jelölést használ. A siker, hiba és információ külön szöveg/háttér szerepet kap; állapotot szöveg is közöl.

| Sablon | Munkafelület / navigáció | Művelet / fő szöveg | SHARD |
|---|---|---|---|
| Dalaran | #f5f2f8 / #2b203e | #654586 / #2c2238 | #86621e |
| Icecrown | #152335 / #101b2a | #b9daf7 / #f0f5fb | #d9c18c |
| Chronicle | #fff / #f0f1f3 | #305b75 / #202d39 | #725817 |

A teljes `--rp-*` felülírás a sidecar `extensions.themes` mezőjében szerepel. Az item rarity színe tartalomjelzés; a közös item-tooltip minden sablonban saját sötét, olvasható palettát tart.

## Typography

Segoe UI és rendszerbetűs tartalék a kezelőfelület; Georgia a Dalaran/Icecrown szójel, Chronicle rendszerbetűt használ. A frontmatter szerepei a közös skála tényleges értékei. A főcím mobilon 24 px; a mezők mobilon 16 px-esek. Táblázatok 13 px-esek, kiegészítő sorok 12 px-esek. Pénzügyi értékek tabuláris számjegyet és tördelhető hosszú összegeket kapnak.

## Layout

Dalaran oldalsávja 232 px, 1100 px alatt 210 px; a tartalom rugalmas. Icecrown és Chronicle felső navigációt használ. A shell teljes nézetmagasságú, külső lekerekítés nélkül; a főtartalom oldalsó távolsága 24 px.

760 px-nél és alatta egy oszlop, 16 px oldalsó távolság és kétoszlopos fejlécmezők működnek; a navigáció Menü gombbal nyitható. A lábléc a munkaterülethez igazodik. A lapozott grid szűrői a saját fejléchez tartoznak; a hosszú cella törik, a széles adatrács saját görgetőteret használ. Az egyedi Store/Trade/Armory szabályok komponensszintűek.

## Elevation & Depth

A közös rendszerben és item-tooltipben `box-shadow: none`; a felületeket tónus és 1 px-es körvonal választja el. A gombok háttér-/szövegszíne 160 ms `ease` átmenettel vált; `prefers-reduced-motion` esetén az átmenet kikapcsol.

## Shapes

A panel 12 px, vezérlő és tooltip 7 px, chip 6 px, státuszcímke 5 px, karakterszint 10 px sugarú. A Chronicle panel 0 px sugarú, alsó elválasztóval.

## Components

- **Buttons:** legalább 44 px magasak; közös padding 10 × 12 px. Az elsődleges hover fényessége .94, a nyomott gombé .95; disabled opacity .6. A fókusz 3 px arany körvonal, 3 px eltolással.
- **Inputs / Selects:** natív, címkézett mezők; ugyanaz a 7 px-es forma és fókusz. Az autocomplete billentyűzettel kezelhető.
- **Navigation:** valódi linkek, aktív útvonaljelölés; a márkanév a főoldalra mutat. A nyelv kiválasztása azonnal alkalmazódik. Adminnavigáció csak az adminterületen jelenik meg.
- **Chips / Panels:** SHARD-chip arany tónussal; szöveges státuszcímke külön siker/hiba-változattal. A panel a közös belső távolságot használja, a Chronicle változat lapos jegyzéksor.
- **Grids / Item preview:** szerveroldali lapozás és szűrés; az item előnézete hoverre és billentyűfókuszra nyílik. A részletes megnyitás külön link marad.
- **Feedback:** betöltéskor a kapcsolódó vezérlők zároltak; hiba, üres találat és bizonytalan művelet külön szöveges állapot. A tiltott művelet mellett a blokkoló ok olvasható. A Dummy állapot mindig láthatóan szintetikus.

## Do's and Don'ts

### Do:

- **Do** tartsd meg a Dalaran lila műveletszínét és az arany SHARD-hierarchiát.
- **Do** őrizd meg a 44 px-es kezelőfelületet, a 3 px-es látható fókuszt és a szöveges állapotokat.
- **Do** ellenőrizd a hosszú árakat és fordításokat mindhárom sablonban, mobilon is.
- **Do** tartsd angolul a WoW-neveket, rarity/skill/stat és BoP/BoE kifejezéseket.

### Don't:

- **Don't** adj dekoratív árnyékot vagy képi díszletet a lapos munkafelülethez.
- **Don't** használd az aranyat általános elsődleges gombszínként.
- **Don't** tüntesd fel a Dummy választ vagy a bizonytalan műveletet igazolt éles teljesítésként.
- **Don't** cseréld a közös shellt vagy az admin/játékos határt oldalspecifikus kerülőútra.
