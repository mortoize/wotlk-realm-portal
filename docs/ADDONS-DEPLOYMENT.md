# Initial addon candidate delivery receipt

Initial publication2026-12-20 from clean source `fe0a9c3298ef73b75af3f2e38494677c69dd4f04`, on `feature/recommended-addons`. This is a deployable test candidate, not a replacement release/tag for v0.5.0-RC3 or an integration into main. The image product version is inherited0.5.0-RC3; the Git revision and immutable digest identify this newer build. The rolling `latest` tags were not changed.

| Image | Immutable reference |
|---|---|
| Functions | `proget.ovinet.hu/eu-ronique-docker/acore/ac-wotlk-portal-functions@sha256:f1c1ca565c60c9dc40fb006271134695e64e328a5a8b1df981c9e6ea50d052d6` |
| Web | `proget.ovinet.hu/eu-ronique-docker/acore/ac-wotlk-portal-web@sha256:064969e485c86401da2b907fbecb7316e29e1bf9a060c93d9135f550fe5c0166` |

Both use tag `git-fe0a9c3298ef`. The publisher verifies registry manifests/config digests and OCI source labels. Internal image documentation includes `IMAGE.md`, the central README, `docs/ADDONS.md`, EF migration instructions and the other operator documents under `/usr/share/doc/realmportal`.

Subsequent candidates use new immutable Git tags and retain this initial publication. Current deployment source/digests, including the metadata-quota optimization, are recorded in [PR13](https://github.com/mortoize/wotlk-realm-portal/pull/13).

## Monster rollout evidence

The user's deployment authorization targets only `portal-functions` and `portal-web` in the existing `wotlk` project/network. Public feature URL: <https://wotlk.ovinet.hu/addons>; GM source editor: <https://wotlk.ovinet.hu/admin/addons>. Native Trade remains unavailable pending the separate module session.

The current CI results, observed deployment status, native-preservation checks and live published-package checks are attached to [PR13](https://github.com/mortoize/wotlk-realm-portal/pull/13), so publication is not confused with an observed runtime promotion. The guarded rollout writes its actual `deployment-receipt.json` on Monster in the private backup directory, after checking health, image provenance, migrations, unchanged native containers/configuration and network.

Fresh backup prepared before rollout: `/root/wotlk/local/deployments/portal-addons-20261220-081314Z`. The own-DB dump is32,235,456 bytes uncompressed; gzip SHA256 `1df0496309120e67f93738bb7100b69b5f64e0a1f465d82401d6c47c4bd98050`. Private configuration/key archive SHA256 `c0811966579126e837151e4df3c9a78c825b2ed8c81c6d39995fa335ba617058`. These private files stay on Monster and are not shipped in source/images.

Reviewed migration `20261220075608_RecommendedAddons` creates only `realmportal.portal_addon_catalog` and its own EF history entry. Existing own-DB CRUD grants suffice; runtime `ApplyMigrations=false` is preserved. No game database/core/module/image, compose base/network, SQL/auth/world service or secret configuration needs replacement.

## Rollback

The backup retains the previous portal image manifest and image environment file. On an image/health failure, the guarded rollout restores those two image-reference files and recreates only the two portal services with `--no-deps`. Keep the additive catalog table and portal backup; do not drop populated data or downgrade native schemas as an image rollback. The previous deployed portal source is `a1284d89054600df669a3b425e0e071a8ffc7a74`, documented in [Trade deployment](TRADE-DEPLOYMENT.md).
