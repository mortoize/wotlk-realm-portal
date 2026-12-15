# Security

Do not put credentials, recovery codes, email challenge tokens, account dumps or exploit payloads containing personal data in a public issue. For a sensitive report, use this repository's private vulnerability reporting when available, or contact the maintainer through their GitHub profile to arrange a private channel.

The portal is designed for family/test WotLK environments. Publish Web behind HTTPS; keep Functions, MySQL and SOAP private. Preserve the portal security/Data Protection volumes and existing native TOTP key. Shared WotLK accounts, GM scope and actual native permissions are authoritative. An admin URL is a separate authorization scope, not a replacement for authentication.

Supported operational guidance is in [security/setup](docs/SECURITY-SETUP.md), [configuration](docs/CONFIGURATION.md) and [operations](docs/OPERATIONS.md). RC releases identify remaining acceptance limits in their notes. No promise of security certification or live payment-provider acceptance is implied by automated tests.
