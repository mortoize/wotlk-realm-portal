# Release procedure

This procedure publishes this repository's own product. Upstream writes/PRs are forbidden. User acceptance precedes main integration and the release; publication and deployment are separate actions. Never move a published tag or replace an existing asset/image tag. Existing historical releases retain their original format.

## Prepare the source

1. Implement and verify on `feature/` or `fix/`; update current guides and changelog. Keep dated evidence historical.
2. Before acceptance, choose the next unused version. Update `VERSION`, `package.json`, and both root version fields in `package-lock.json` together. Own product versions are `MAJOR.MINOR.PATCH`, `-RCn` or `-betan`; prerelease numbers start at1. Native/provider acceptance gates still require RC rather than an unsupported stable claim.
3. After user acceptance, merge into this own repository's `main` with history preserved. Push and wait for the exact main commit's successful `ci.yml` push run. Work from a clean checkout of that source SHA.

Requirements: Python3.11+, Git, authenticated GitHub CLI (`gh`), Docker with buildx, registry publication access and sufficient disk. `gh` must read origin main/CI and create Releases in this own repository. The scripts never log application secrets. Review notes using [.github/release-template.md](../.github/release-template.md).

## Publish the two images

In PowerShell:

```powershell
$releaseVersion = (Get-Content VERSION -Raw).Trim()
python scripts/publish-portal-images.py --tag "v$releaseVersion"
```

For POSIX shells use `--tag "v$(cat VERSION)"`. Omitting `--tag` creates an explicit `git-SHA` candidate image; it is not an official Release image. Official tags must match `vVERSION`, source must already belong to origin main, and live exact-commit main CI must pass. Existing remote image tags with different config content are refused. Both published manifests/config digests are checked and saved to ignored `artifacts/portal.images.lock.json`.

`--latest` is permitted only for an explicitly selected official stable release. RC/beta and candidate images are rejected before Docker publication if that option is supplied. RC/beta GitHub Releases also use `prerelease=true` and `latest=false`.

## Package, publish and verify

Use a new empty directory for each candidate; no existing bundle is overwritten:

```powershell
python scripts/release-portal.py prepare --directory artifacts/release-candidate
python scripts/release-portal.py verify --directory artifacts/release-candidate
# Write reviewed notes to artifacts/release-notes.md using the versioned template.
python scripts/release-portal.py publish --directory artifacts/release-candidate --notes artifacts/release-notes.md
python scripts/release-portal.py verify --tag "v$releaseVersion"
```

`prepare` rechecks main/CI, the official image lock and actual pulled image configurations. It compares all embedded public docs/templates with the exact source commit using stopped, network-disabled temporary containers. It creates a Git source ZIP (including Git's embedded commit comment), verifies CRC, paths and source/package versions, and produces five assets:

| Asset | Contents |
|---|---|
| `RealmPortal-VERSION-source.zip` | Exact committed source; no local artifacts, credentials or client media |
| `RealmPortal-VERSION-verification.json` | Exact CI run/attempt, source/version and both image-documentation observations |
| `portal.images.lock.json` | Both immutable registry references and image configuration digests |
| `manifest.json` | Canonical schema1 source/tag/channel, CI, both images and asset SHA256 values |
| `SHA256SUMS` | SHA256 for the other four downloadable assets |

`publish` verifies the bundle again, requires the matching clean source and live successful main CI, refuses an existing tag, then creates the appropriate release/prerelease with all assets. It immediately downloads the public assets and checks GitHub asset digests, checksum inventory, ZIP/source identity, public tag, image-lock consistency and release channel. A failure is an incomplete release workflow requiring investigation, not permission to overwrite it.

Read-only `verify` also recognizes the last published 0.6.0-RC2 four-asset layout (`SHA256SUMS.txt` and no canonical manifest). New releases always use the five-asset format. Older historical layouts are not silently reinterpreted or republished by this tool.

Checksums detect corruption and inconsistency; they are not an independent publisher signature. Authenticating the release source still relies on the repository/registry access and the exact CI evidence. The tools do not claim native gameplay or real payment acceptance.

## Finish

Record the public URL and immutable image pair. Retire the completed feature branch after integration and successful release verification. Deploy only under the task's separate authorization, using [operations](OPERATIONS.md) backups and rollback. Preserve database/key volumes and native images/network; do not activate deferred integrations as part of packaging.
