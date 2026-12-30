# Changelog & Releases

Release notes below are embedded directly from each stack's canonical `CHANGELOG.md` at build time so documentation never drifts.

## Release Automation & OIDC Notes

- **Bootstrap sentinel**: Initial repository state uses `0.0.0-dev` (skipped by release CD). Public releases begin at `1.0.0` via an intentional release PR.
- **Independent tags**: `backend-vX.Y.Z` (GitHub Packages + optional `NuGet.org`) and `frontend-vX.Y.Z` (GitHub Release + optional `pub.dev` OIDC).
- **One-time `pub.dev` bootstrap**: Because `pub.dev` requires initial registration before GitHub Actions OIDC can be enabled, a maintainer performs the first audited `pub.dev` publish after PR CI passes, enables OIDC, and sets repository variable `PUBDEV_PUBLISH_ENABLED=true`.
- **Environment Required Reviewers**: Enable Required Reviewers on `nuget-production` / `pubdev-production` only after `NUGET_API_KEY` / `PUBDEV_PUBLISH_ENABLED=true` are configured, since GitHub pauses for approval before executing step-level graceful-skip logic.

## Backend

<!--@include: ../../backend/CHANGELOG.md{3,}-->

## Frontend

<!--@include: ../../frontend/ducdang_platform/CHANGELOG.md{3,}-->
