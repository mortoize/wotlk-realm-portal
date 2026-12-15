# Profil, levélküldés és napi jutalom — 2026-12-15

A `feature/totp-mail-setup` felhasználói teszteléséhez tartozó javításcsomag. A Web továbbra is kizárólag a Functions HTTP API-ját használja; a natív adatbázis/core/mod és a játék szerverfolyamatai nem változnak. Saját MySQL: két additív EF-migráció, `Policies_DailyRewardAmount` alapértékkel 1 és külön `portal_profiles` tábla. A runtime DDL-jogot nem kap.

## Viselkedés és ellenőrzés

| Requirement | Evidence |
| --- | --- |
| Külön levélnapló, öt nyelvű sablon, tesztlevél nyelve | `AdminMailProviderTemplatesAndDummyInboxWorkAtMobileAndDesktop`, `MailTestReturnsExactReceiptAndUsesSelectedTemplateLanguage` |
| Küldés helyi visszajelzése, saját receipt, hibák és bizonytalan eredmény | `MailSendFeedbackTracksOwnReceiptProcessingOutcomesAndRequestFailures`, `AcceptedMailIsNotReportedAsDeliveredAndSensitivePayloadIsRemoved`, `AmbiguousMailIsNotAutomaticallyRetried` |
| Recovery TXT, normál és korlátozott belépés külön kerete | `PlayerTotpEnrollmentRecoveryAndRestrictedSessionAreClickable` |
| Hosszabb session, aktivitás, abszolút maximum és visszavonás | `NativeSessionIdleExpirySlidesAndRevocationStillWins`, `NativeSessionAbsoluteCapCannotBeExtendedByActivity`, `NativeEnrollmentSessionStaysLimitedToTenMinutesDespiteActivity`, `SessionHeartbeatRefreshesOnlyRecentVisibleActivityAndStopsOnDispose` |
| Állítható napi SHARD-összeg, egyszeriség és MySQL-mentés | `ConfigurableDailyRewardUsesAmountForManualAndAutomaticWorldEntryOnce`, `MySqlPortalStateReopensAndDoesNotAliasReturnedSettings`, `DailyRewardAmountRejectsOutOfRangeValues`, `DailyRewardAmountAcceptsInclusiveBounds` |
| Opcionális privát profil, avatar, nyelv és ütközéskezelés | `ProfileAvatarBioAndLanguageSaveReloadRemoveAndApplyOnNextLogin`, `ProfileIsOptionalPrivateAndRejectsCrossDomainOrEnrollmentAccess`, `ProfileRejectsInvalidFieldsAndUnsafeAvatarDataWithoutSaving`, `AvatarAcceptsResizedJpegAndRejectsOversizeOrBrokenImageEnvelope`, `ProfileEfReopensByAccountRefAndRejectsStaleRevision` |
| Szerepkörös security/status, mobilnézet és három téma | `DailyRewardAdminAmountAndRoleShellStayUsableAcrossThemesAndWidths` |

A teljes helyi .NET/MySQL-kör 208 sikeres eset, kihagyás nélkül; az általános UI/API-kör 43 sikeres eset. A kibővített security/profil/mail Playwright-kör 7 sikeres esetet tartalmaz. A TRX és a két JSON-riport valódi futási kimenetből, XML/JSON-parserrel is ellenőrzött. Az öt katalógus 1392 kulcsot tartalmaz; a placeholderek és 95 védett WoW-kifejezés ellenőrzése sikeres.

A vizuális review egy javítandó hibát talált: a széles levélnapló mobilon levágta a jobb oldali oszlopokat. A javítás a saját táblázatrégió görgetését és billentyűzetes fókuszjelzését biztosítja; a Playwright tényleges görgetést és az utolsó oszlop elérhetőségét vizsgálja. A témafelvételek animáció nélkül, a mobil státuszfelvétel valóban 390 px-en készül. Az Impeccable ítélete: **ship — Verdict Pass, javítási kör 1**, nincs nyitott érdemi finding a javítási körben. A jegyzőkönyv a helyi `.impeccable/review/security-feedback` könyvtárban van.

## A bizonyíték határa

Az automatikus levélküldési próbák Dummy/fake transporttal futnak; valódi üzenetet nem küldenek. Az O365 Shared Mailbox tesztlevelének kézbesítését a felhasználó igazolta. A frissítés megőrzi a meglévő provider-konfigurációt, titkokat, egyedi sablonokat, TOTP- és recovery-állapotot. Az avatarkép a saját privát profil része; nem publikus Armory-adat. A natív napi aktivitás/jutalmazás bekötése változatlanul külön feladat.

A testagent önellenőrzés az assertion-quality és test-gap-analysis szerint történt: pontos DTO/body/összeg, jogosultsági tiltás, egyszeriség, tárolási újranyitás, érvénytelen bemenet, határérték, session-óra és állapotváltás szerepel. Mutation teszt nem futott. A Git-metadata munkajegyzet és a futási képek/riportok nem kerülnek a repositoryba.
