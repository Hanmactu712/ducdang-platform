import fs from 'node:fs';
import path from 'node:path';
import { pathToFileURL } from 'node:url';

function findCoberturaFiles(dir) {
  const found = [];
  if (!fs.existsSync(dir)) return found;
  for (const entry of fs.readdirSync(dir, { withFileTypes: true })) {
    const full = path.join(dir, entry.name);
    if (entry.isDirectory()) {
      found.push(...findCoberturaFiles(full));
    } else if (entry.isFile() && entry.name === 'coverage.cobertura.xml') {
      found.push(full);
    }
  }
  return found;
}

export function evaluateBackendCoverage(testResultsRoot) {
  const files = findCoberturaFiles(testResultsRoot);
  if (files.length === 0) {
    throw new Error(`No coverage.cobertura.xml files found under ${testResultsRoot}`);
  }

  // Merge hit counts per (filename, lineNumber) across all test suites for DucDang.Platform
  const lineHits = new Map();

  for (const xmlFile of files) {
    const xml = fs.readFileSync(xmlFile, 'utf8');
    const pkgMatches = xml.matchAll(/<package\b[^>]*name="DucDang\.Platform"[^>]*>([\s\S]*?)<\/package>/g);
    for (const pkgMatch of pkgMatches) {
      const pkgBody = pkgMatch[1];
      const classMatches = pkgBody.matchAll(/<class\b[^>]*name="([^"]+)"[^>]*filename="([^"]+)"[^>]*>([\s\S]*?)<\/class>/g);
      for (const cls of classMatches) {
        const className = cls[1];
        const fileName = cls[2].replaceAll('\\', '/');
        if (
          className.includes('System.Text.RegularExpressions.Generated') ||
          fileName.endsWith('.g.cs')
        ) {
          continue;
        }
        const lineMatches = cls[3].matchAll(/<line\b[^>]*number="(\d+)"[^>]*hits="(\d+)"/g);
        for (const lm of lineMatches) {
          const key = `${fileName}:${lm[1]}`;
          const hits = Number(lm[2]);
          const prev = lineHits.get(key) ?? 0;
          if (hits > prev) {
            lineHits.set(key, hits);
          } else if (!lineHits.has(key)) {
            lineHits.set(key, hits);
          }
        }
      }
    }
  }

  const linesValid = lineHits.size;
  let linesCovered = 0;
  for (const hits of lineHits.values()) {
    if (hits > 0) linesCovered += 1;
  }

  const percentage = linesValid === 0 ? 0 : (linesCovered / linesValid) * 100;
  return { filesCount: files.length, linesCovered, linesValid, percentage };
}

const isMain = process.argv[1] && import.meta.url === pathToFileURL(path.resolve(process.argv[1])).href;
if (isMain) {
  const args = process.argv.slice(2);
  const thresholdIdx = args.indexOf('--threshold');
  const threshold = thresholdIdx !== -1 && args[thresholdIdx + 1] ? Number(args[thresholdIdx + 1]) : 80;
  const root = path.resolve(path.dirname(new URL(import.meta.url).pathname.replace(/^\/([A-Za-z]:)/, '$1')), '..');
  const result = evaluateBackendCoverage(path.join(root, 'backend', 'tests'));
  console.log(
    `Backend DucDang.Platform coverage: ${result.percentage.toFixed(2)}% (${result.linesCovered}/${result.linesValid} lines across ${result.filesCount} Cobertura report(s); threshold ${threshold.toFixed(1)}%).`,
  );
  if (result.percentage < threshold) {
    console.error(`Coverage gate FAILED: ${result.percentage.toFixed(2)}% < ${threshold.toFixed(1)}%`);
    process.exit(1);
  }
}
