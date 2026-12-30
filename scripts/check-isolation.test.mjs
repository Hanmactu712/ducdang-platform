import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { scanDirectory } from './check-isolation.mjs';

test('scanDirectory flags case-insensitive forbidden brand tokens, any @trace comment, and secret tokens', () => {
  const tmp = fs.mkdtempSync(path.join(os.tmpdir(), 'iso-test-'));
  try {
    const brand = ['Ai', 'fora'].join('');
    const traceTag = ['@', 'trace'].join('');
    const pat = ['ghp_', '123456789012345678901234567890123456'].join('');
    fs.writeFileSync(path.join(tmp, 'Bad.cs'), [
      `public const string Policy = "${brand}CorsPolicy";`,
      `/// ${traceTag} US-059-01 | spec: specs/059-core-backend-platform/spec.md`,
      `/// ${traceTag} US-059-02`,
      `const key = "${pat}";`,
    ].join('\n'));
    fs.writeFileSync(path.join(tmp, 'Good.cs'), 'public sealed class PlatformHostOptions {}');

    const findings = scanDirectory(tmp);
    assert.equal(findings.length, 4);
    assert.ok(findings.some((f) => f.rule === 'no-brand-identifier'));
    assert.equal(findings.filter((f) => f.rule === 'no-internal-trace-comment').length, 2);
    assert.ok(findings.some((f) => f.rule === 'no-literal-secret'));
  } finally {
    fs.rmSync(tmp, { recursive: true, force: true });
  }
});

test('scanDirectory passes clean product-agnostic repository content', () => {
  const tmp = fs.mkdtempSync(path.join(os.tmpdir(), 'iso-clean-'));
  try {
    fs.writeFileSync(path.join(tmp, 'Platform.cs'), 'namespace DucDang.Platform.Primitives;');
    assert.deepEqual(scanDirectory(tmp), []);
  } finally {
    fs.rmSync(tmp, { recursive: true, force: true });
  }
});
