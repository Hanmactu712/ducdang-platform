import fs from 'node:fs';
import path from 'node:path';
import { pathToFileURL } from 'node:url';

export function evaluateFrontendCoverage(lcovPath) {
  if (!fs.existsSync(lcovPath)) {
    throw new Error(`LCOV file not found: ${lcovPath}`);
  }
  const content = fs.readFileSync(lcovPath, 'utf8');
  let includeFile = false;
  let linesFound = 0;
  let linesHit = 0;
  let filesIncluded = 0;

  for (const rawLine of content.split(/\r?\n/)) {
    if (rawLine.startsWith('SF:')) {
      const sf = rawLine.slice(3).replaceAll('\\', '/');
      const isExcluded =
        /lib\/l10n\/.*_localizations.*\.dart$/.test(sf) ||
        /\.g\.dart$/.test(sf);
      includeFile = !isExcluded;
      if (includeFile) filesIncluded += 1;
    } else if (includeFile && rawLine.startsWith('LF:')) {
      linesFound += Number(rawLine.slice(3));
    } else if (includeFile && rawLine.startsWith('LH:')) {
      linesHit += Number(rawLine.slice(3));
    } else if (rawLine === 'end_of_record') {
      includeFile = false;
    }
  }

  const percentage = linesFound === 0 ? 0 : (linesHit / linesFound) * 100;
  return { filesIncluded, linesHit, linesFound, percentage };
}

const isMain = process.argv[1] && import.meta.url === pathToFileURL(path.resolve(process.argv[1])).href;
if (isMain) {
  const args = process.argv.slice(2);
  const lcovIdx = args.indexOf('--lcov');
  const thresholdIdx = args.indexOf('--threshold');
  const root = path.resolve(path.dirname(new URL(import.meta.url).pathname.replace(/^\/([A-Za-z]:)/, '$1')), '..');
  const lcovPath = lcovIdx !== -1 && args[lcovIdx + 1]
    ? path.resolve(args[lcovIdx + 1])
    : path.join(root, 'frontend', 'ducdang_platform', 'coverage', 'lcov.info');
  const threshold = thresholdIdx !== -1 && args[thresholdIdx + 1] ? Number(args[thresholdIdx + 1]) : 80;
  const result = evaluateFrontendCoverage(lcovPath);
  console.log(
    `Frontend ducdang_platform coverage: ${result.percentage.toFixed(2)}% (${result.linesHit}/${result.linesFound} lines across ${result.filesIncluded} files; threshold ${threshold.toFixed(1)}%).`,
  );
  if (result.percentage < threshold) {
    console.error(`Coverage gate FAILED: ${result.percentage.toFixed(2)}% < ${threshold.toFixed(1)}%`);
    process.exit(1);
  }
}
