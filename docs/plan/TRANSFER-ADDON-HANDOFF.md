# Deferred stock-client transfer addon

Status: **deferred by the user**. This session implements the portal only. Do not edit AzerothCore or implement an addon here.

The accepted design is preserved in [WARMANE-FULL-TRANSFER.md](WARMANE-FULL-TRANSFER.md), especially “Transfer addon and collection contract”, “Password-encrypted envelope” and “Requested obfuscation and release constraints”.

The future independent addon runs on original WotLK 3.3.5a / Interface 30300 / stock Lua 5.1. No ElvUI, DataStore, LuaJIT, WrathClassicAPI, desktop helper or modified client requirement. Guide the player through identity, quest query/log, achievements/criteria, bags/personal bank/keyring, professions/recipes, talents/Glyphs, mounts/companions and combat-pet/stable collection. Wait for actual events/results; distinguish complete-empty, unavailable and inapplicable. Freeze one generation, then ask for export password and confirmation; never persist the password or raw collection.

Remaining addon gates:

- Prove exact stock APIs and collection fidelity in a real supported client, including cache/event timing, pet/stable and item-instance limits.
- Choose and validate maintained crypto implementation, stock-client randomness/ticket handling, incremental KDF responsiveness and interoperability with an admitted portal reader. The portal's review-format JWE reader is a concrete **receiver/test contract**, not evidence that a compatible stock-Lua exporter exists. Do not promise that contract as an already accepted addon implementation.
- Preserve the heavy-obfuscation request and unresolved publication-policy issue in the full plan. Obfuscation is never authenticity.
- Review licenses and release/source-publication requirements; establish a separate product repo and ordinary release cycle.

Portal captures and synthetic fixtures do not prove source ownership. Public corroboration and explicit GM acceptance remain necessary. Native staging/apply/receipt support is a separate server-session prerequisite, including quarantine and duplicate-reward suppression.
