# Security Policy

For an overview of `ytup`'s OAuth PKCE flow, least-privilege scopes, protected token and state storage, secret redaction, and `InputFileGuard`, see [Security design](docs/architecture/security.md).

## Supported Versions

Only the latest published release receives security updates.

| Version | Supported |
| --- | --- |
| Latest release (`0.8.x`) | Yes |
| Older releases | No |

## Reporting a Vulnerability

Please do **not** open a public GitHub issue for security vulnerabilities.

1. **Preferred — GitHub Private Vulnerability Reporting**: open a confidential advisory at [https://github.com/justinyoo/ytup/security/advisories/new](https://github.com/justinyoo/ytup/security/advisories/new).
2. **Fallback email**: if you cannot use GitHub advisories, email **justin (dot) yoojh (at) gmail (dot) com**.

Please include:

- A description of the vulnerability and affected component (CLI, core library, npm launcher, skills, or release pipeline)
- Steps to reproduce or a minimal proof of concept
- Potential impact (such as token exposure, path traversal, or OAuth bypass)
- Any suggested mitigation or fix

Never include real OAuth tokens, refresh tokens, or active `client_secret.json` files in a report.

## Response and Disclosure Process

- We aim to acknowledge reports within **48 hours** and provide status updates as we investigate.
- Once confirmed, we will develop and test a fix privately, release a patched version (to NuGet, npm, and GitHub Releases), and publish a GitHub Security Advisory.
- Reporters will be credited in the advisory and release notes unless they prefer to remain anonymous.
