import fs from 'node:fs';
import path from 'node:path';
import { pathToFileURL } from 'node:url';

const ALLOWED_LICENSES = new Set([
  'MIT',
  'Apache-2.0',
  'BSD-2-Clause',
  'BSD-3-Clause',
  'ISC',
  'OFL-1.1',
]);

export function isSpdxExpressionAllowed(expr) {
  const cleaned = String(expr).replace(/[()]/g, '').trim();
  if (!cleaned) return false;
  const branches = cleaned.split(/\s+OR\s+/i).map((b) => b.trim());
  return branches.some((branch) => {
    const parts = branch.split(/\s+AND\s+/i).map((p) => p.trim());
    return parts.every((p) => ALLOWED_LICENSES.has(p));
  });
}

function findFiles(dir, fileName) {
  const out = [];
  if (!fs.existsSync(dir)) return out;
  for (const e of fs.readdirSync(dir, { withFileTypes: true })) {
    if (e.name === 'bin' || e.name === 'obj' || e.name === 'node_modules' || e.name === '.dart_tool') continue;
    const full = path.join(dir, e.name);
    if (e.isDirectory()) out.push(...findFiles(full, fileName));
    else if (e.isFile() && e.name === fileName) out.push(full);
  }
  return out;
}

function parseTrivyIgnoreLicenses(yamlText) {
  const ids = [];
  const match = /^licenses:\s*(\[\])?/m.exec(yamlText);
  if (!match) return ids;
  if (match[1] === '[]') return ids;
  for (const line of yamlText.split(/\r?\n/)) {
    const idMatch = /^\s*-\s*id:\s*([^\s#]+)/.exec(line);
    if (idMatch) ids.push(idMatch[1].trim());
  }
  return ids;
}

const isMain = process.argv[1] && import.meta.url === pathToFileURL(path.resolve(process.argv[1])).href;
if (isMain) {
  const args = process.argv.slice(2);
  const allowMissingDocsLock = args.includes('--allow-missing-docs-lockfile');
  const scriptDir = path.dirname(new URL(import.meta.url).pathname.replace(/^\/([A-Za-z]:)/, '$1'));
  const repoRoot = path.resolve(scriptDir, '..');
  const errors = [];

  // 1. Validate trivy.yaml policy
  const trivyPath = path.join(repoRoot, 'trivy.yaml');
  if (!fs.existsSync(trivyPath)) {
    errors.push('Missing trivy.yaml');
  } else {
    const trivyText = fs.readFileSync(trivyPath, 'utf8');
    for (const lic of ALLOWED_LICENSES) {
      if (!trivyText.includes(lic)) {
        errors.push(`trivy.yaml missing allowed license ${lic}`);
      }
    }
    for (const required of ['CRITICAL', 'HIGH', 'exit-code: 1', 'vuln', 'secret', 'license', 'full: true']) {
      if (!trivyText.includes(required)) {
        errors.push(`trivy.yaml missing required setting '${required}'`);
      }
    }
  }

  // 2. Validate 1:1 parity between license-exceptions.json and .trivyignore.yaml
  const excPath = path.join(repoRoot, 'license-exceptions.json');
  const ignPath = path.join(repoRoot, '.trivyignore.yaml');
  if (!fs.existsSync(excPath) || !fs.existsSync(ignPath)) {
    errors.push('Missing license-exceptions.json or .trivyignore.yaml');
  } else {
    const excData = JSON.parse(fs.readFileSync(excPath, 'utf8'));
    const exceptions = Array.isArray(excData.exceptions) ? excData.exceptions : [];
    const ignoredIds = parseTrivyIgnoreLicenses(fs.readFileSync(ignPath, 'utf8'));

    if (exceptions.length !== ignoredIds.length) {
      errors.push(`Parity mismatch: license-exceptions.json has ${exceptions.length} entry(ies), .trivyignore.yaml has ${ignoredIds.length}.`);
    }

    for (const exc of exceptions) {
      if (!exc.package || !exc.scope || !exc.license || !exc.justification) {
        errors.push(`Invalid exception schema entry: ${JSON.stringify(exc)}`);
      }
      if (exc.scope === 'docs-site-dev' && (exc.package.startsWith('DucDang.') || exc.package === 'ducdang_platform')) {
        errors.push(`docs-site-dev exception strictly forbidden on shipped package '${exc.package}'`);
      }
      if (exc.scope === 'spdx-or-dual' && !isSpdxExpressionAllowed(exc.license)) {
        errors.push(`spdx-or-dual exception '${exc.package}' (${exc.license}) has no allow-listed SPDX branch`);
      }
      if (!ignoredIds.includes(exc.package)) {
        errors.push(`Exception '${exc.package}' missing corresponding .trivyignore.yaml entry`);
      }
    }
  }

  // 3. Verify committed lockfiles exist across backend, frontend, and docs-site
  const nugetLocks = findFiles(path.join(repoRoot, 'backend'), 'packages.lock.json');
  if (nugetLocks.length < 14) {
    errors.push(`Expected >=14 backend packages.lock.json files, found ${nugetLocks.length}`);
  }
  const pubLocks = [
    path.join(repoRoot, 'frontend/ducdang_platform/pubspec.lock'),
    path.join(repoRoot, 'frontend/samples/flutter_platform_sample/pubspec.lock'),
  ];
  for (const lock of pubLocks) {
    if (!fs.existsSync(lock)) {
      errors.push(`Missing committed Flutter lockfile: ${path.relative(repoRoot, lock)}`);
    }
  }
  const docsLock = path.join(repoRoot, 'docs-site/package-lock.json');
  if (!allowMissingDocsLock && !fs.existsSync(docsLock)) {
    errors.push('Missing committed docs-site/package-lock.json');
  }

  if (errors.length > 0) {
    for (const err of errors) console.error(`ERROR: ${err}`);
    process.exit(1);
  }
  console.log('License & trivy.yaml check passed.');
}
