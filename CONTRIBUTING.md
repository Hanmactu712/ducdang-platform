# Contributing to ducdang-platform

Thank you for contributing to `ducdang-platform`.

## Standards & Hygiene

1. **Product-agnostic purity**: Never introduce product-specific brand identifiers, private endpoints, internal `@trace` references, or secrets. Run `node scripts/check-isolation.mjs` before opening a PR.
2. **Permissive OSS only**: All dependencies and assets must comply with the permissive allow-list (`MIT`, `Apache-2.0`, `BSD-2-Clause`, `BSD-3-Clause`, `ISC`, `OFL-1.1`). Audited exceptions require synchronized entries in `license-exceptions.json` and `.trivyignore.yaml`.
3. **Zero warnings & >=80% coverage**:
   - Backend: `TreatWarningsAsErrors=true`, `CS1591`/`CS1573` XML docs required on all public members, `NuGetAuditMode=all`, aggregate `>=80%` line coverage.
   - Frontend: `very_good_analysis` with `--fatal-infos`, `public_member_api_docs`, aggregate `>=80%` line coverage (excluding generated `lib/l10n/*_localizations*.dart` and `*.g.dart`).

## Cross-OS NuGet Lockfile Policy

- All backend `.csproj` projects MUST remain **RID-agnostic** (do not set `<RuntimeIdentifier>` or `<RuntimeIdentifiers>`) so committed `packages.lock.json` files generated on Windows restore cleanly on Linux (`ubuntu-latest`) CI runners via:
  ```bash
  dotnet restore backend/DucDang.Platform.sln --locked-mode
  ```
- When intentionally adding, removing, or upgrading NuGet packages, regenerate lockfiles with:
  ```bash
  dotnet restore backend/DucDang.Platform.sln --force-evaluate
  ```
  and commit the updated `packages.lock.json` files in the same pull request.

## Versioning & Releases

- Authoritative versions live in:
  - Backend: `backend/src/DucDang.Platform/DucDang.Platform.csproj` (`<Version>`) + `backend/CHANGELOG.md`
  - Frontend: `frontend/ducdang_platform/pubspec.yaml` (`version:`) + `frontend/ducdang_platform/CHANGELOG.md`
- Repository bootstrap starts at `0.0.0-dev` (skipped by release CD).
- Every release PR bumping a version must add a matching `## [X.Y.Z]` section with non-empty release notes to that stack's `CHANGELOG.md`.
- Run `node scripts/validate-version-changelog.mjs --stack backend` and `--stack frontend` locally before pushing.
