# Local WotLK client media

Export display data from your own 3.3.5a client for the portal's existing local viewer:

```powershell
node tools/client-media/export.mjs --client 'E:/World of Warcraft 3.3.5a' --locale enUS --output 'D:/WotLK/Web/_media/client' --plan
node tools/client-media/export.mjs --client 'E:/World of Warcraft 3.3.5a' --locale enUS --output 'D:/WotLK/Web/_media/client'
```

The client is opened read-only. The output must be outside the client. The exporter resolves MPQ patch priority, includes character/item models, textures, icons and DBC data, follows referenced model textures, and writes a per-file SHA256 manifest. Review `skipped` before using a pack; it should be empty. Extraction requires sufficient disk space for the uncompressed files.

Mount the output at the Web container's `/app/media/client` read-only and recreate or restart only the Web container to rebuild its media index. Monster uses the existing `/data/wotlk/portal/media/client` bind mount. No CDN or extra container is needed. A media pack belongs on the operator's private server; **never commit it, upload it to GitHub, or include it in either published Docker image**.

`Archive.js`, `chain.js`, `crypt.js`, and `explode.js` are MIT-licensed MPQ reader helpers from the wotlk-viewer project by Axel Cocat; see [LICENSE](LICENSE). Their original copyright and license remain intact. Blizzard client files are not covered by that code license and are not distributed by this repository.
