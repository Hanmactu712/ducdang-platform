# Security Policy

## Supported Versions

Only the latest stable release of `DucDang.Platform` and `ducdang_platform` receives security fixes.

## Reporting a Vulnerability

Please report suspected vulnerabilities privately via GitHub Security Advisories at:
https://github.com/Hanmactu712/ducdang-platform/security/advisories/new

Do **not** open a public GitHub issue for security vulnerabilities. Include reproduction steps, affected package version, and potential impact. We aim to acknowledge reports within 72 hours.

## Supply-Chain & CI/CD Hardening

- All third-party GitHub Actions are pinned to immutable 40-character commit SHAs.
- PR CI runs with read-only default permissions; publishing executes exclusively on protected `main` branches.
- Automated Trivy (`vuln`, `secret`, `license`), `NuGetAuditMode=all`, CodeQL, and product-isolation scans run on every pull request and release.
