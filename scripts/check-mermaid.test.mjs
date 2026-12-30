import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { extractMermaidBlocks, validateMermaidInDirectory } from './check-mermaid.mjs';

test('extractMermaidBlocks finds fenced mermaid blocks with line numbers', () => {
  const md = '# Title\n\n```mermaid\nflowchart LR\n  A --> B\n```\n';
  const blocks = extractMermaidBlocks(md);
  assert.equal(blocks.length, 1);
  assert.equal(blocks[0].line, 3);
  assert.match(blocks[0].code, /flowchart LR/);
});

test('validateMermaidInDirectory passes valid diagrams and rejects malformed ones', async () => {
  const scriptDir = path.dirname(new URL(import.meta.url).pathname.replace(/^\/([A-Za-z]:)/, '$1'));
  const realDocsSite = path.resolve(scriptDir, '..', 'docs-site');
  const tmpRoot = fs.mkdtempSync(path.join(os.tmpdir(), 'ddp-mermaid-'));
  try {
    const tmpDocs = path.join(tmpRoot, 'docs');
    fs.mkdirSync(tmpDocs, { recursive: true });
    // Link docs-site so require resolves from repo docs-site/node_modules
    fs.symlinkSync(realDocsSite, path.join(tmpRoot, 'docs-site'), 'junction');

    fs.writeFileSync(path.join(tmpDocs, 'good.md'), '```mermaid\nflowchart LR\n  A[Start] --> B[End]\n```\n');
    const ok = await validateMermaidInDirectory(tmpDocs);
    assert.equal(ok.errors.length, 0);
    assert.equal(ok.blockCount, 1);

    fs.writeFileSync(path.join(tmpDocs, 'bad.md'), '```mermaid\nflowchart LR\n  A --->\n```\n');
    const bad = await validateMermaidInDirectory(tmpDocs);
    assert.ok(bad.errors.length >= 1);
  } finally {
    fs.rmSync(tmpRoot, { recursive: true, force: true });
  }
});
