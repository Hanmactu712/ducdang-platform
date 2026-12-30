import fs from 'node:fs';
import path from 'node:path';
import { pathToFileURL } from 'node:url';

const SKIP_DIRS = new Set([
  '.git',
  'bin',
  'obj',
  'TestResults',
  'node_modules',
  '.dart_tool',
  'build',
  'dist',
  '.vitepress',
  'artifacts',
  'coverage',
]);

const SKIP_EXTS = new Set([
  '.png',
  '.jpg',
  '.jpeg',
  '.gif',
  '.webp',
  '.ico',
  '.woff',
  '.woff2',
  '.ttf',
  '.otf',
  '.nupkg',
  '.snupkg',
  '.dll',
  '.pdb',
  '.exe',
  '.zip',
  '.gz',
]);

// Build forbidden patterns dynamically so this file contains zero literal hits when self-scanned.
const RULES = [
  {
    id: 'no-brand-identifier',
    regex: new RegExp(['ai', 'fora'].join(''), 'i'),
  },
  {
    id: 'no-internal-trace-comment',
    regex: new RegExp('^\\s*\\/\\/\\/?\\s*' + ['@', 'trace'].join('') + '\\b', 'i'),
  },
  {
    id: 'no-literal-secret',
    regex: new RegExp(
      [
        ['ghp_', '[A-Za-z0-9]{36}'].join(''),
        ['AKIA', '[0-9A-Z]{16}'].join(''),
        ['-----BEGIN ', '[A-Z ]*PRIVATE KEY-----'].join(''),
        ['oy2', '[a-z0-9]{43}'].join(''),
      ].join('|'),
    ),
  },
];

function shouldSkipDir(dirName, fullPath, rootDir) {
  if (dirName === '.vitepress') {
    const rel = path.relative(rootDir, fullPath).replaceAll('\\', '/');
    return rel.endsWith('.vitepress/cache') || rel.endsWith('.vitepress/dist');
  }
  return SKIP_DIRS.has(dirName);
}

/**
 * Recursively scans a directory for forbidden legacy brand identifiers,
 * internal trace comments, and literal secret patterns.
 *
 * @param {string} rootDir
 * @returns {Array<{ file: string, line: number, rule: string, excerpt: string }>}
 */
export function scanDirectory(rootDir) {
  const findings = [];
  const absRoot = path.resolve(rootDir);

  function walk(currentDir) {
    const entries = fs.readdirSync(currentDir, { withFileTypes: true });
    for (const entry of entries) {
      const fullPath = path.join(currentDir, entry.name);
      if (entry.isDirectory()) {
        if (entry.name === '.vitepress') {
          const vpEntries = fs.readdirSync(fullPath, { withFileTypes: true });
          for (const vpEntry of vpEntries) {
            const vpFull = path.join(fullPath, vpEntry.name);
            if (vpEntry.isDirectory()) {
              if (vpEntry.name !== 'cache' && vpEntry.name !== 'dist') {
                walk(vpFull);
              }
            } else if (vpEntry.isFile()) {
              scanFile(vpFull);
            }
          }
          continue;
        }
        if (!shouldSkipDir(entry.name, fullPath, absRoot)) {
          walk(fullPath);
        }
        continue;
      }
      if (entry.isFile()) {
        scanFile(fullPath);
      }
    }
  }

  function scanFile(filePath) {
    const ext = path.extname(filePath).toLowerCase();
    if (SKIP_EXTS.has(ext)) {
      return;
    }
    const content = fs.readFileSync(filePath, 'utf8');
    if (content.includes('\0')) {
      return;
    }
    const relFile = path.relative(absRoot, filePath).replaceAll('\\', '/');
    const lines = content.split(/\r?\n/);
    for (let i = 0; i < lines.length; i += 1) {
      const lineText = lines[i];
      for (const rule of RULES) {
        if (rule.regex.test(lineText)) {
          findings.push({
            file: relFile,
            line: i + 1,
            rule: rule.id,
            excerpt: lineText.trim().slice(0, 140),
          });
        }
      }
    }
  }

  walk(absRoot);
  return findings;
}

function parseRootArg(argv) {
  const idx = argv.indexOf('--root');
  if (idx !== -1 && argv[idx + 1]) {
    return argv[idx + 1];
  }
  return path.resolve(path.dirname(new URL(import.meta.url).pathname.replace(/^\/([A-Za-z]:)/, '$1')), '..');
}

const isMain = process.argv[1] && import.meta.url === pathToFileURL(path.resolve(process.argv[1])).href;
if (isMain) {
  const targetDir = parseRootArg(process.argv.slice(2));
  const findings = scanDirectory(targetDir);
  if (findings.length > 0) {
    for (const f of findings) {
      console.error(`${f.file}:${f.line}:${f.rule}: ${f.excerpt}`);
    }
    console.error(`Isolation check failed (${findings.length} finding(s)).`);
    process.exit(1);
  }
  console.log('Isolation check passed (0 findings).');
}
