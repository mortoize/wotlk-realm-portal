# TOTP/mail/setup első ellenőrzése — 2026-12-15

A későbbi javítások és a jelenlegi 208/43/7 tesztkör: [profil és levelezés ellenőrzése](SECURITY-FEEDBACK-VERIFICATION.md).

Feature: `feature/totp-mail-setup`; alapja az elfogadásra váró `feature/wotlk-foundations` b10e339. Külön saját PR mutatja csak az új csomag diffjét. Éles telepítés, core/mod módosítás és natív szerver-újraindítás nem történt ebben a körben.

## Automatizált bizonyíték

- Release build:0warning/0error; mindkét Docker image sikeresen épül és nem root felhasználóval egészségesen indul.
- .NET:185/185 sikeres,0kihagyott. Ebben64 új teszt és a korábbi121 szerepel. Izolált MySQL8.4.13 a127.0.0.1:17831 címen; a migrációk és natív SQL-adapter valódi DB-vel futottak.
- Korábbi UI/API:40 sikeres a teljes42-es körben; az új `securityOnly:false` sessionmező miatt érintett két pontos válaszelvárás javítása után célzott2/2 sikeres. A CI a teljes kört újra futtatja.
- Új security Playwright:3/3 sikeres; anonim setup/jogosultság, játékos TOTP/recovery és korlátozott session, admin provider/sablonmentés/előnézet és új Dummy outbox-üzenet.1440/768/390px.
- Lokalizáció:5×1332kulcs, egyező placeholderek,95 védett WoW-kifejezés.
- Izolált konfigurálatlan Native Functions: liveness működik; token nélkül nincs kapcsolat-/adminadat; operátori tokennel a hiányzó kapcsolatok és ismeretlen adminállapot jelenik meg; runtime nem vált Dummyra.
- Külön Native Web-próba: a telepítő mind az öt lépése betöltődik1440/390px-en. A lépésváltás utáni címsorra várunk a screenshot előtt; oldalirányú teljesoldal-túlcsordulás nincs.

## Követelmény és teszt

| Requirement | Evidence |
| --- | --- |
| Közös natív faktor, proof előtt nincs aktiválás | `NativeFactorEncryptionMatchesExistingCoreReader`, `EnrollmentRequiresPasswordAndDoesNotActivateBeforeProof` |
| Core master key egyezés | `NativeMasterDigestUsesCoreBigNumberHexNormalization`, `MismatchedCoreMasterKeyBlocksEnrollmentBeforeNativeWrite` |
| Recovery egyszer használható, restricted session | `ConcurrentRecoveryConsumesExactlyOnceAndRequiresPasswordToReenroll`, `EnrollmentOnlySessionCannotChangeEmailOrDisableFactor` |
| Valódi Native session visszavonása | `NativeLoginEnforcesMandatoryEnrollmentAndRevokesSessionsOnFactorChange` |
| Igazolt e-mail és TOTP-t megtartó jelszóreset | `RequiredEmailDefersNativeAccountUntilVerified`, `PasswordResetCannotBypassOrRemoveExistingTotp` |
| Mentés/concurrency/kulcsvédelem | `SecurityEfPersistsOnlyEncryptedSecretsAndResumesAcrossInstances`, `SecurityEfConcurrentWritersDoNotLoseRecoveryConsumptionOrOutbox` |
| Megszakadt natív írás folytatása | `RegistrationResumesAfterNativeAccountWasCommitted`, `EmailConfirmationResumesAfterNativeEmailWasCommitted`, `PasswordResetResumesOnlyWithSameNewPasswordAfterCommit`, `FactorCommitReconcilesOnNextLoginWithoutRestoringOldRecovery` |
| Első GM csak proof után | `FirstAdminReceivesNoAccountOrRoleBeforeTotpProof`, `VerifiedFirstAdminIsActualGlobalWotlkAccountWithRecovery`, `NativeFirstAdminNeedsVerifiedFactorAndBootstrapConnection` |
| OAuth és biztonságos maileredmények | `OAuthUsesPkceBindsStateToAdminSessionAndConsumesIt`, `AmbiguousMailIsNotAutomaticallyRetried`, `GraphRateLimitRetriesButServerFailureIsAmbiguous` |
| Vészhelyreállítás | `LocalOperatorRecoveryRequiresHumanGlobalGmAndKeepsVerifiedEmail`, `MissingInstallationKeyNeverGeneratesAnUnrelatedReplacement` |

## Bizonyíték határa

A Graph/Gmail protokollt fake HTTP-vel, a TOTP-t az ellenőrzött saját core formátumával és Argon2-fixture-rel teszteltük. Valódi O365/Gmail/SMTP-hitelesítő adat és kézbesítés nincs igazolva; tényleges játékclient-belépést nem állítunk. A core kötelező párosítási/replay-korlátját a [beállítási leírás](SECURITY-SETUP.md) részletezi.

A tesztönellenőrzés minden64 új módszert és a3 böngészős esetet áttekintette az assertion-quality és test-gap-analysis skillek szerint. Nem futott mutation teszt. Nem külön hibainjektált eset: elsőadmin-létrehozás utáni folyamatleállás és saját audit/security-tranzakció rollbackhibája. A TLS/OAuth szolgáltatói interoperabilitás az üzemeltető saját fiókjával vizsgálandó.

A testagent munkajegyzet a nem stage-elhető Git-metadata könyvtárban, a futási TRX/JSON/képernyőképek ignored artifacts/.impeccable/review alatt vannak; titkot vagy kliensmédiát nem publikálunk.
