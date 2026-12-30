import fs from 'node:fs';
import path from 'node:path';
import { createRequire } from 'node:module';
import { pathToFileURL } from 'node:url';

function findMarkdownFiles(dir) {
  const out = [];
  if (!fs.existsSync(dir)) return out;
  for (const e of fs.readdirSync(dir, { withFileTypes: true })) {
    const full = path.join(dir, e.name);
    if (e.isDirectory()) {
      if (e.name === 'node_modules' || e.name === '.vitepress') continue;
      out.push(...findMarkdownFiles(full));
    } else if (e.isFile() && e.name.endsWith('.md')) {
      out.push(full);
    }
  }
  return out;
}

export function extractMermaidBlocks(markdown) {
  const blocks = [];
  const re = /```mermaid\s*\r?\n([\s\S]*?)\r?\n```/g;
  let match;
  while ((match = re.exec(markdown)) !== null) {
    const line = markdown.slice(0, match.index).split(/\r?\n/).length;
    blocks.push({ line, code: match[1] });
  }
  return blocks;
}

export async function validateMermaidInDirectory(docsDir) {
  const require = createRequire(path.join(path.dirname(docsDir), 'docs-site', 'package.json'));
  const { Window } = require('happy-dom');
  const window = new Window();
  globalThis.window = window;
  globalThis.document = window.document;
  globalThis.DOMParser = window.DOMParser;

  const mermaidMod = await import(pathToFileURL(require.resolve('mermaid')).href);
  const mermaid = mermaidMod.default ?? mermaidMod;
  mermaid.initialize({ startOnLoad: false, securityLevel: 'strict' });

  const errors = [];
  let blockCount = 0;

  for (const file of findMarkdownFiles(docsDir)) {
    const text = fs.readFileSync(file, 'utf8');
    const blocks = extractMermaidBlocks(text);
    for (const block of blocks) {
      blockCount += 1;
      try {
        await mermaid.parse(block.code);
      } catch (err) {
        errors.push(`${path.relative(docsDir, file)}:${block.line}: ${err?.message ?? err}`);
      }
    }
  }

  return { blockCount, errors };
}

const isMain = process.argv[1] && import.meta.url === pathToFileURL(path.resolve(process.argv[1])).href;
if (isMain) {
  const scriptDir = path.dirname(new URL(import.meta.url).pathname.replace(/^\/([A-Za-z]:)/, '$1'));
  const repoRoot = path.resolve(scriptDir, '..');
  const docsDir = path.join(repoRoot, 'docs');
  const { blockCount, errors } = await validateMermaidInDirectory(docsDir);
  if (errors.length > 0) {
    for (const e of errors) console.error(`MERMAID ERROR: ${e}`);
    process.exit(1);
  }
  console.log(`Mermaid check passed (${blockCount} diagram block(s) validated).`);
}
