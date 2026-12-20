# Third-party notices and credits

RealmPortal-owned code is Copyright ©2026 Mortoize, MIT; see [LICENSE](LICENSE). Third-party libraries retain their own copyright and license terms. The OCI `licenses=MIT` label describes the portal's license, not a relicensing of its dependencies or game data.

## Browser bundle

| Dependency | Version | Credit/license |
| --- | --- | --- |
| [@roboto_/wotlk-viewer-core](https://github.com/r-o-b-o-t-o/wotlk-viewer) | 1.1.2 | Axel Cocat / r-o-b-o-t-o; [MIT text](docs/licenses/wotlk-viewer-MIT.txt) |
| [three.js](https://github.com/mrdoob/three.js) | Resolved in package-lock.json | three.js authors; [MIT text](docs/licenses/three-MIT.txt) |

The locally generated viewer bundle includes `viewer.js.LEGAL.txt` with linked legal comments and the complete upstream viewer/three license notices. No external viewer server is deployed. Esbuild and Playwright are build/test tools; their pinned versions and transitive dependencies are recorded in `package-lock.json`.

## .NET dependencies

The direct native/Functions package versions are explicit in their project files. License metadata is supplied by each package; linked NuGet pages and package contents are the authority for the full terms and transitive dependencies.

| Package | Version | License metadata/credit |
| --- | --- | --- |
| [MySqlConnector](https://www.nuget.org/packages/MySqlConnector/3.0.0) | 3.0.0 | MIT, Bradley Grainger |
| [Microting.EntityFrameworkCore.MySql](https://www.nuget.org/packages/Microting.EntityFrameworkCore.MySql/10.0.13) | 10.0.13 | MIT, Pomelo contributors (Laurents Meyer, Caleb Lloyd, Yuko Zheng) and maintained continuation |
| [jose-jwt](https://www.nuget.org/packages/jose-jwt/5.3.0) | 5.3.0 | MIT, Dmitry Vsekhvalnov; [full notice](docs/licenses/jose-jwt-MIT.txt), also included in Functions output |
| [MailKit](https://www.nuget.org/packages/MailKit/5.1.0) | 5.1.0 | MIT, Jeffrey Stedfast; includes MimeKit dependencies |
| [Isopoh.Cryptography.Argon2](https://www.nuget.org/packages/Isopoh.Cryptography.Argon2/2.0.0) | 2.0.0 | Michael Heyman; package LICENSE file |
| [Otp.NET](https://www.nuget.org/packages/Otp.NET/1.4.1) | 1.4.1 | Kyle Spearrin; package LICENSE.txt |
| [QRCoder](https://www.nuget.org/packages/QRCoder/1.9.0) | 1.9.0 | MIT, Raffael Herrmann / Shane Krueger |
| [PayPalServerSDK](https://www.nuget.org/packages/PayPalServerSDK/2.4.0) | 2.4.0 | Package LICENSE; included at `licenses/PayPalServerSDK.LICENSE.txt` in the Functions application output |
| [Stripe.net](https://www.nuget.org/packages/Stripe.net/53.2.1) | 53.2.1 | Stripe / Jayme Davis; package LICENSE file |
| [Microsoft.Azure.Functions.Worker](https://www.nuget.org/packages/Microsoft.Azure.Functions.Worker/2.52.0) | 2.52.0 | Microsoft/open-source contributors; package license metadata |
| [Microsoft.Azure.Functions.Worker.Extensions.Http](https://www.nuget.org/packages/Microsoft.Azure.Functions.Worker.Extensions.Http/3.3.0) | 3.3.0 | Microsoft/open-source contributors; package license metadata |

.NET/ASP.NET/EF Core, the Microsoft Functions runtime and their transitive libraries retain their own notices and licenses. Runtime base images also contain operating-system dependencies; this repository's MIT license does not replace those terms. `dotnet list RealmPortal.slnx package --include-transitive` and `npm ls --all` enumerate the installed dependency graph for an audit.

## Native products and game media

[AzerothCore](https://github.com/azerothcore/azerothcore-wotlk), [mod-playerbots](https://github.com/mod-playerbots/mod-playerbots), [mod-fastforward](https://github.com/archaicprose/mod-fastforward), [mod-dungeon-master](https://github.com/trauntrow/mod-dungeon-master) and Mortoize's forks are independent products. Their upstream/fork copyright, authors and license obligations remain unchanged. The installation examples consume their existing images and do not bundle their source into this portal's license.

World of Warcraft game names/assets belong to their respective owners. Game client data is operator-supplied, read-only media and is excluded from public source, portal images and release source archives. No client download is provided. RealmPortal is an independent family/test-server portal; the product title does not imply endorsement by the game publisher or payment/mail providers.

The pinned Node `jose` 6.3.1 (Filip Skokan, MIT) is a test-only dependency for independent JWE interoperability fixtures; it is not shipped in the browser bundle. Its full license is in the npm package.
