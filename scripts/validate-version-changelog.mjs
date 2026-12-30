import { execFileSync } from 'node:child_process';
import fs from 'node:fs';
import path from 'node:path';
import { pathToFileURL } from 'node:url';

const SEMVER_RE = /^(\d+)\.(\d+)\.(\d+)(?:-([0-9A-Za-z.-]+))?$/;
const BOOTSTRAP_VERSION = '0.0.0-dev';

function parseSemVer(version) {
  const match = SEMVER_RE.exec(String(version).trim());
  if (!match) return null;
  const pre = match[4] ? match[4].split('.') : null;
  if (pre && pre.some((id) => id.length === 0)) return null;
  return {
    major: Number(match[1]),
    minor: Number(match[2]),
    patch: Number(match[3]),
    prerelease: pre,
    raw: match[0],
  };
}

export function compareSemVer(aStr, bStr) {
  const a = parseSemVer(aStr);
  const b = parseSemVer(bStr);
  if (!a || !b) throw new Error(`Invalid SemVer comparison: ${aStr} vs ${bStr}`);

  if (a.major !== b.major) return a.major - b.major;
  if (a.minor !== b.minor) return a.minor - b.minor;
  if (a.patch !== b.patch) return a.patch - b.patch;

  if (!a.prerelease && !b.prerelease) return 0;
  if (!a.prerelease) return 1;
  if (!b.prerelease) return -1;

  const len = Math.max(a.prerelease.length, b.prerelease.length);
  for (let i = 0; i < len; i += 1) {
    const ai = a.prerelease[i];
    const bi = b.prerelease[i];
    if (ai === undefined) return -1;
    if (bi === undefined) return 1;
    const aNum = /^\d+$/.test(ai);
    const bNum = /^\d+$/.test(bi);
    if (aNum && bNum) {
      const diff = Number(ai) - Number(bi);
      if (diff !== 0) return diff;
    } else if (aNum) {
      return -1;
    } else if (bNum) {
      return 1;
    } else if (ai !== bi) {
      return ai < bi ? -1 : 1;
    }
  }
  return 0;
}

function escapeRegex(s) {
  return s.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
}

function extractChangelogSection(changelogContent, version) {
  const lines = String(changelogContent).split(/\r?\n/);
  const headingRe = new RegExp(`^## \\[${escapeRegex(version)}\\](?:\\s|$)`);
  const startIdx = lines.findIndex((line) => headingRe.test(line));
  if (startIdx === -1) return null;

  const body = [];
  for (let i = startIdx + 1; i < lines.length; i += 1) {
    if (/^## \s|^## \[/.test(lines[i])) break;
    body.push(lines[i]);
  }
  const trimmed = body.join('\n').trim();
  return trimmed.length > 0 ? trimmed : null;
}

export function validateVersionAndChangelog({
  stack,
  version,
  existingTags = [],
  changelogContent = '',
  isHeadAtLatestTag = false,
}) {
  const prefix = `${stack}-v`;
  const parsed = parseSemVer(version);
  if (!parsed) {
    return {
      valid: false,
      shouldRelease: false,
      isPrerelease: false,
      releaseNotes: '',
      error: `Invalid SemVer 2.0.0 version '${version}' for stack '${stack}'.`,
    };
  }

  const stackVersions = existingTags
    .filter((t) => t.startsWith(prefix))
    .map((t) => t.slice(prefix.length))
    .filter((v) => parseSemVer(v) !== null)
    .sort(compareSemVer);

  const latestVersion = stackVersions.length > 0 ? stackVersions[stackVersions.length - 1] : null;
  const isPrerelease = parsed.prerelease !== null;

  if (version === BOOTSTRAP_VERSION) {
    if (latestVersion !== null) {
      return {
        valid: false,
        shouldRelease: false,
        isPrerelease: true,
        releaseNotes: '',
        error: `Version '${version}' is a downgrade below existing tag '${prefix}${latestVersion}'.`,
      };
    }
    return {
      valid: true,
      shouldRelease: false,
      isPrerelease: true,
      releaseNotes: '',
      error: null,
    };
  }

  if (latestVersion !== null) {
    const cmp = compareSemVer(version, latestVersion);
    if (cmp < 0) {
      return {
        valid: false,
        shouldRelease: false,
        isPrerelease,
        releaseNotes: '',
        error: `Version '${version}' is a downgrade below latest tag '${prefix}${latestVersion}'.`,
      };
    }
    if (cmp === 0 && !isHeadAtLatestTag) {
      return {
        valid: true,
        shouldRelease: false,
        isPrerelease,
        releaseNotes: '',
        error: null,
      };
    }
  }

  const releaseNotes = extractChangelogSection(changelogContent, version);
  if (!releaseNotes) {
    return {
      valid: false,
      shouldRelease: false,
      isPrerelease,
      releaseNotes: '',
      error: `Missing or empty '## [${version}]' section in ${stack} CHANGELOG.md.`,
    };
  }

  return {
    valid: true,
    shouldRelease: true,
    isPrerelease,
    releaseNotes,
    error: null,
  };
}

function readStackInputs(repoRoot, stack) {
  if (stack === 'backend') {
    const csproj = fs.readFileSync(path.join(repoRoot, 'backend/src/DucDang.Platform/DucDang.Platform.csproj'), 'utf8');
    const match = /<Version>([^<]+)<\/Version>/.exec(csproj);
    if (!match) throw new Error('Could not find <Version> in DucDang.Platform.csproj');
    const changelogContent = fs.readFileSync(path.join(repoRoot, 'backend/CHANGELOG.md'), 'utf8');
    return { version: match[1].trim(), changelogContent };
  }
  if (stack === 'frontend') {
    const pubspec = fs.readFileSync(path.join(repoRoot, 'frontend/ducdang_platform/pubspec.yaml'), 'utf8');
    const match = /^version:\s*([^\s#]+)/m.exec(pubspec);
    if (!match) throw new Error('Could not find version: in pubspec.yaml');
    const changelogContent = fs.readFileSync(path.join(repoRoot, 'frontend/ducdang_platform/CHANGELOG.md'), 'utf8');
    return { version: match[1].trim(), changelogContent };
  }
  throw new Error(`Unknown stack: ${stack}`);
}

function readGitTagState(repoRoot, stack) {
  const prefix = `${stack}-v`;
  let tagsRaw = '';
  try {
    tagsRaw = execFileSync('git', ['tag', '-l', `${prefix}*`], { cwd: repoRoot, encoding: 'utf8' });
  } catch {
    return { existingTags: [], isHeadAtLatestTag: false };
  }
  const existingTags = tagsRaw.split(/\r?\n/).map((t) => t.trim()).filter(Boolean);
  if (existingTags.length === 0) return { existingTags, isHeadAtLatestTag: false };

  const sorted = [...existingTags]
    .filter((t) => parseSemVer(t.slice(prefix.length)) !== null)
    .sort((a, b) => compareSemVer(a.slice(prefix.length), b.slice(prefix.length)));
  if (sorted.length === 0) return { existingTags, isHeadAtLatestTag: false };

  const latestTag = sorted[sorted.length - 1];
  try {
    const headCommit = execFileSync('git', ['rev-parse', 'HEAD'], { cwd: repoRoot, encoding: 'utf8' }).trim();
    const tagCommit = execFileSync('git', ['rev-list', '-n', '1', latestTag], { cwd: repoRoot, encoding: 'utf8' }).trim();
    return { existingTags, isHeadAtLatestTag: headCommit === tagCommit };
  } catch {
    return { existingTags, isHeadAtLatestTag: false };
  }
}

const isMain = process.argv[1] && import.meta.url === pathToFileURL(path.resolve(process.argv[1])).href;
if (isMain) {
  const args = process.argv.slice(2);
  const stackIdx = args.indexOf('--stack');
  const stack = stackIdx !== -1 ? args[stackIdx + 1] : '';
  const writeOutput = args.includes('--write-github-output');
  if (stack !== 'backend' && stack !== 'frontend') {
    console.error('Usage: node scripts/validate-version-changelog.mjs --stack <backend|frontend> [--write-github-output]');
    process.exit(1);
  }
  const scriptDir = path.dirname(new URL(import.meta.url).pathname.replace(/^\/([A-Za-z]:)/, '$1'));
  const repoRoot = path.resolve(scriptDir, '..');
  const { version, changelogContent } = readStackInputs(repoRoot, stack);
  const { existingTags, isHeadAtLatestTag } = readGitTagState(repoRoot, stack);
  const result = validateVersionAndChangelog({ stack, version, existingTags, changelogContent, isHeadAtLatestTag });

  if (!result.valid) {
    console.error(`[${stack}] Version/changelog validation FAILED: ${result.error}`);
    process.exit(1);
  }

  const tag = `${stack}-v${version}`;
  if (version === BOOTSTRAP_VERSION) {
    console.log(`[${stack}] bootstrap ${version} (should_release=false)`);
  } else {
    console.log(`[${stack}] valid ${version} (tag=${tag}, should_release=${result.shouldRelease}, is_prerelease=${result.isPrerelease})`);
  }

  if (writeOutput && process.env.GITHUB_OUTPUT) {
    const out = [
      `version=${version}`,
      `tag=${tag}`,
      `should_release=${result.shouldRelease}`,
      `is_prerelease=${result.isPrerelease}`,
      'release_notes<<EOF_NOTES',
      result.releaseNotes,
      'EOF_NOTES',
      '',
    ].join('\n');
    fs.appendFileSync(process.env.GITHUB_OUTPUT, out, 'utf8');
  }
}
