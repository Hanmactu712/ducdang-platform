import fs from 'node:fs';
import path from 'node:path';

const scriptDir = path.dirname(new URL(import.meta.url).pathname.replace(/^\/([A-Za-z]:)/, '$1'));
const repoRoot = path.resolve(scriptDir, '..');
const wfDir = path.join(repoRoot, '.github', 'workflows');
const REQUIRED_WORKFLOWS = ['ci.yml', 'release-backend.yml', 'release-frontend.yml', 'docs-pages.yml'];
const errors = [];

for (const name of REQUIRED_WORKFLOWS) {
  const full = path.join(wfDir, name);
  if (!fs.existsSync(full)) {
    errors.push(`Missing workflow: .github/workflows/${name}`);
    continue;
  }
  const text = fs.readFileSync(full, 'utf8');
  if (text.includes('\t')) errors.push(`${name}: contains tab indentation`);
  for (const key of ['name:', 'on:', 'permissions:', 'concurrency:', 'jobs:']) {
    if (!new RegExp(`^${key}`, 'm').test(text)) {
      errors.push(`${name}: missing top-level key '${key}'`);
    }
  }
  // 40-char SHA pinning on every uses:
  const usesLines = text.split(/\r?\n/).filter((l) => /^\s*-?\s*uses:/.test(l));
  for (const line of usesLines) {
    if (!/@[0-9a-f]{40}\b/.test(line)) {
      errors.push(`${name}: unpinned action -> ${line.trim()}`);
    }
  }
  if (name === 'ci.yml') {
    for (const bad of ['packages: write', 'contents: write', 'pages: write']) {
      if (text.includes(bad)) errors.push(`ci.yml: forbidden write permission '${bad}'`);
    }
    if (!text.includes('security-events: write')) errors.push('ci.yml: missing job-scoped security-events: write on codeql-backend');
    if (!text.includes('fetch-depth: 0')) errors.push('ci.yml: missing fetch-depth: 0');
    if (!text.includes('if: always()')) errors.push('ci.yml: missing if: always() on ci-summary');
    if (!text.includes('dorny/paths-filter')) errors.push('ci.yml: missing dorny/paths-filter');
    if (!text.includes('scripts/check-isolation.test.mjs')) errors.push('ci.yml: missing check-isolation.test.mjs execution');
    if (!text.includes('scripts/validate-version-changelog.test.mjs')) errors.push('ci.yml: missing validate-version-changelog.test.mjs execution');
    if (!text.includes('scripts/check-mermaid.test.mjs')) errors.push('ci.yml: missing check-mermaid.test.mjs execution');
    if (!text.includes('trivy-config: trivy.yaml')) errors.push('ci.yml: missing trivy-config: trivy.yaml');
    if (!text.includes('trivyignores: .trivyignore.yaml')) errors.push('ci.yml: missing trivyignores: .trivyignore.yaml');
    if (!text.includes('github.event.pull_request.head.repo.full_name == github.repository')) {
      errors.push('ci.yml: missing fork-PR CodeQL upload guard');
    }
  }
  if (name === 'release-backend.yml') {
    if (!text.includes('cancel-in-progress: false')) errors.push('release-backend.yml: missing cancel-in-progress: false');
    if (!text.includes('fetch-depth: 0')) errors.push('release-backend.yml: missing fetch-depth: 0');
    if (!text.includes('nuget-production')) errors.push('release-backend.yml: missing nuget-production environment');
    if (!text.includes('NUGET_API_KEY')) errors.push('release-backend.yml: missing NUGET_API_KEY');
    if (!text.includes('--skip-duplicate')) errors.push('release-backend.yml: missing --skip-duplicate');
    if (!text.includes('scan-ref: backend')) errors.push('release-backend.yml: missing stack-scoped Trivy backend ref');
  }
  if (name === 'release-frontend.yml') {
    if (!text.includes('cancel-in-progress: false')) errors.push('release-frontend.yml: missing cancel-in-progress: false');
    if (!text.includes('fetch-depth: 0')) errors.push('release-frontend.yml: missing fetch-depth: 0');
    if (!text.includes('pubdev-production')) errors.push('release-frontend.yml: missing pubdev-production environment');
    if (!text.includes('PUBDEV_PUBLISH_ENABLED')) errors.push('release-frontend.yml: missing PUBDEV_PUBLISH_ENABLED');
    if (!text.includes('id-token: write')) errors.push('release-frontend.yml: missing id-token: write for pub.dev OIDC');
    if (!text.includes('scan-ref: frontend')) errors.push('release-frontend.yml: missing stack-scoped Trivy frontend ref');
  }
  if (name === 'docs-pages.yml') {
    if (!text.includes('cancel-in-progress: false')) errors.push('docs-pages.yml: missing cancel-in-progress: false');
    if (!text.includes('github-pages')) errors.push('docs-pages.yml: missing github-pages environment');
    if (!text.includes('id-token: write')) errors.push('docs-pages.yml: missing id-token: write');
    for (const trigger of ['backend/CHANGELOG.md', 'frontend/ducdang_platform/CHANGELOG.md', 'DucDang.Platform.csproj', 'pubspec.yaml']) {
      if (!text.includes(trigger)) errors.push(`docs-pages.yml: missing trigger path ${trigger}`);
    }
  }
}

if (errors.length > 0) {
  for (const e of errors) console.error(`ERROR: ${e}`);
  process.exit(1);
}
console.log('All 4 workflows passed structural and security contract checks.');
