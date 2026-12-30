import test from 'node:test';
import assert from 'node:assert/strict';
import { validateVersionAndChangelog } from './validate-version-changelog.mjs';

const VALID_CHANGELOG = `# Changelog

## [Unreleased]

- Pending

## [1.0.0] - 2026-12-30

- Initial public release.
`;

test('bootstrap 0.0.0-dev is valid when no prior stack tag exists and skips release', () => {
  const res = validateVersionAndChangelog({
    stack: 'backend',
    version: '0.0.0-dev',
    existingTags: [],
    changelogContent: '## [0.0.0-dev]\n- Bootstrap\n',
    isHeadAtLatestTag: false,
  });
  assert.equal(res.valid, true);
  assert.equal(res.shouldRelease, false);
});

test('reverting to 0.0.0-dev after a prior stack tag fails as downgrade', () => {
  const res = validateVersionAndChangelog({
    stack: 'backend',
    version: '0.0.0-dev',
    existingTags: ['backend-v1.0.0'],
    changelogContent: '## [0.0.0-dev]\n- Bootstrap\n',
    isHeadAtLatestTag: false,
  });
  assert.equal(res.valid, false);
});

test('1.0.0 with matching changelog section sets shouldRelease=true and extracts notes', () => {
  const res = validateVersionAndChangelog({
    stack: 'backend',
    version: '1.0.0',
    existingTags: [],
    changelogContent: VALID_CHANGELOG,
    isHeadAtLatestTag: false,
  });
  assert.equal(res.valid, true);
  assert.equal(res.shouldRelease, true);
  assert.equal(res.isPrerelease, false);
  assert.match(res.releaseNotes, /Initial public release/);
});

test('unchanged version equal to latestTag on non-tag commit passes PR CI and skips CD', () => {
  const res = validateVersionAndChangelog({
    stack: 'frontend',
    version: '1.0.0',
    existingTags: ['frontend-v1.0.0'],
    changelogContent: VALID_CHANGELOG,
    isHeadAtLatestTag: false,
  });
  assert.equal(res.valid, true);
  assert.equal(res.shouldRelease, false);
});

test('version equal to latestTag on exact tagged commit triggers idempotent retry', () => {
  const res = validateVersionAndChangelog({
    stack: 'backend',
    version: '1.0.0',
    existingTags: ['backend-v1.0.0'],
    changelogContent: VALID_CHANGELOG,
    isHeadAtLatestTag: true,
  });
  assert.equal(res.valid, true);
  assert.equal(res.shouldRelease, true);
});

test('pre-release 1.0.0-rc.1 sorts strictly below 1.0.0 and sets isPrerelease=true', () => {
  const rcRelease = validateVersionAndChangelog({
    stack: 'backend',
    version: '1.0.0-rc.1',
    existingTags: [],
    changelogContent: '## [1.0.0-rc.1]\n- Release candidate.\n',
    isHeadAtLatestTag: false,
  });
  assert.equal(rcRelease.valid, true);
  assert.equal(rcRelease.shouldRelease, true);
  assert.equal(rcRelease.isPrerelease, true);

  const promote = validateVersionAndChangelog({
    stack: 'backend',
    version: '1.0.0',
    existingTags: ['backend-v1.0.0-rc.1'],
    changelogContent: VALID_CHANGELOG,
    isHeadAtLatestTag: false,
  });
  assert.equal(promote.valid, true);
  assert.equal(promote.shouldRelease, true);

  const downgrade = validateVersionAndChangelog({
    stack: 'backend',
    version: '1.0.0-rc.1',
    existingTags: ['backend-v1.0.0'],
    changelogContent: '## [1.0.0-rc.1]\n- Bad downgrade.\n',
    isHeadAtLatestTag: false,
  });
  assert.equal(downgrade.valid, false);
});

test('missing section, empty body, or prefix-only match fails validation', () => {
  assert.equal(validateVersionAndChangelog({
    stack: 'backend',
    version: '1.0.0',
    existingTags: [],
    changelogContent: '## [1.0.0-rc.1]\n- Only RC.\n',
    isHeadAtLatestTag: false,
  }).valid, false);

  assert.equal(validateVersionAndChangelog({
    stack: 'backend',
    version: '1.0.0',
    existingTags: [],
    changelogContent: '## [1.0.0]\n\n## [0.9.0]\n- Older.\n',
    isHeadAtLatestTag: false,
  }).valid, false);
});

test('invalid SemVer and downgrade below latest tag fail validation', () => {
  assert.equal(validateVersionAndChangelog({
    stack: 'backend',
    version: 'v1.0.0',
    existingTags: [],
    changelogContent: VALID_CHANGELOG,
    isHeadAtLatestTag: false,
  }).valid, false);

  assert.equal(validateVersionAndChangelog({
    stack: 'backend',
    version: '1.0.0',
    existingTags: ['backend-v1.1.0'],
    changelogContent: VALID_CHANGELOG,
    isHeadAtLatestTag: false,
  }).valid, false);
});
