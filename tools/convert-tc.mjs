// 把 sources/raw/ 的簡體原文轉成繁體，輸出到 sources/tc/。
//
// 用法：node tools/convert-tc.mjs [--only 3,7]

import { readFile, writeFile, mkdir } from 'node:fs/promises';
import { join, dirname } from 'node:path';
import { fileURLToPath } from 'node:url';
import { ARTICLE_IDS, pad } from './sources.mjs';
import { convertArticle, toTraditional } from './lib/convert.mjs';

const ROOT = join(dirname(fileURLToPath(import.meta.url)), '..');
const RAW_DIR = join(ROOT, 'sources', 'raw');
const TC_DIR = join(ROOT, 'sources', 'tc');
const MANIFEST = join(ROOT, 'sources', 'images.json');

/** 拆出 YAML frontmatter 與正文。 */
function splitFrontmatter(text) {
  const m = text.match(/^---\n(.*?)\n---\n\n(.*)$/s);
  if (!m) return { meta: {}, body: text };

  const meta = Object.fromEntries(
    m[1].split('\n').map((line) => {
      const i = line.indexOf(': ');
      return i === -1 ? [line, ''] : [line.slice(0, i), line.slice(i + 2)];
    }),
  );
  return { meta, body: m[2] };
}

function renderFrontmatter(meta) {
  return `---\n${Object.entries(meta).map(([k, v]) => `${k}: ${v}`).join('\n')}\n---\n\n`;
}

async function main() {
  const onlyArg = process.argv.indexOf('--only');
  const targets = onlyArg !== -1
    ? process.argv[onlyArg + 1].split(',').map(Number)
    : ARTICLE_IDS;

  const mapping = JSON.parse(await readFile(MANIFEST, 'utf8'));
  await mkdir(TC_DIR, { recursive: true });

  let totalBefore = 0;
  let totalAfter = 0;

  for (const id of targets) {
    const nn = pad(id);
    const raw = await readFile(join(RAW_DIR, `${nn}.md`), 'utf8');
    const { meta, body } = splitFrontmatter(raw);

    const converted = convertArticle(body, mapping[nn] ?? {});

    const out = renderFrontmatter({
      ...meta,
      title: toTraditional(meta.title ?? ''),
      convertedAt: new Date().toISOString(),
    }) + converted;

    await writeFile(join(TC_DIR, `${nn}.md`), out, 'utf8');

    totalBefore += raw.length;
    totalAfter += out.length;
    console.log(`[${nn}] ${raw.length.toLocaleString()} → ${out.length.toLocaleString()} 字元｜${toTraditional(meta.title ?? '')}`);
  }

  console.log('\n' + '='.repeat(70));
  console.log(`${targets.length} 篇轉換完成`);
  console.log(`體積 ${(totalBefore / 1024).toFixed(0)}KB → ${(totalAfter / 1024).toFixed(0)}KB` +
              `（拆掉 zhida 連結後省下 ${(100 - totalAfter / totalBefore * 100).toFixed(0)}%）`);
}

main();
