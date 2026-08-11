// 抓取 22 篇攻略原文存進 sources/raw/。
//
// 原文只存在 bilibili 與知乎上，隨時可能被刪或改版，因此先整批存檔，
// 後續的簡繁轉換與結構化都以本地存檔為準，不再重複打對方伺服器。
//
// 用法：node tools/fetch-sources.mjs [--only 3,7]

import { writeFile, mkdir } from 'node:fs/promises';
import { join, dirname } from 'node:path';
import { fileURLToPath } from 'node:url';
import { ARTICLE_IDS, ZHIHU_DIRECT, bilibiliUrl, pad } from './sources.mjs';
import {
  fetchViaReader, sleep, extractTitle, extractZhihuMirror, countCleanChars, countImages,
} from './lib/fetcher.mjs';

const ROOT = join(dirname(fileURLToPath(import.meta.url)), '..');
const RAW_DIR = join(ROOT, 'sources', 'raw');

const THROTTLE_MS = 2500;

function frontmatter(meta) {
  const lines = Object.entries(meta)
    .filter(([, v]) => v !== null && v !== undefined)
    .map(([k, v]) => `${k}: ${v}`);
  return `---\n${lines.join('\n')}\n---\n\n`;
}

/**
 * 1–15 篇：先抓 bilibili 取得作者貼的知乎鏡像，再抓知乎當正本。
 * 兩份都留，之後要查證 bilibili 掉了什麼可以直接 diff。
 */
async function fetchWithMirror(id) {
  const biliUrl = bilibiliUrl(id);
  console.log(`   bilibili：${biliUrl}`);
  const biliMd = await fetchViaReader(biliUrl);
  await sleep(THROTTLE_MS);

  const mirror = extractZhihuMirror(biliMd);
  if (!mirror) {
    console.log('   找不到知乎鏡像連結，改用 bilibili 版');
    return { primary: biliMd, primarySource: 'bilibili', primaryUrl: biliUrl, fallback: null, biliUrl };
  }

  console.log(`   知乎鏡像：${mirror}`);
  try {
    const zhihuMd = await fetchViaReader(mirror);
    return {
      primary: zhihuMd, primarySource: 'zhihu', primaryUrl: mirror,
      fallback: biliMd, biliUrl,
    };
  } catch (err) {
    console.log(`   知乎抓取失敗（${err.message}），退回 bilibili 版`);
    return { primary: biliMd, primarySource: 'bilibili', primaryUrl: biliUrl, fallback: null, biliUrl };
  }
}

async function fetchDirect(id) {
  const url = ZHIHU_DIRECT[id];
  console.log(`   知乎：${url}`);
  const md = await fetchViaReader(url);
  return { primary: md, primarySource: 'zhihu', primaryUrl: url, fallback: null, biliUrl: null };
}

async function main() {
  const onlyArg = process.argv.indexOf('--only');
  const targets = onlyArg !== -1
    ? process.argv[onlyArg + 1].split(',').map(Number)
    : ARTICLE_IDS;

  await mkdir(RAW_DIR, { recursive: true });

  const summary = [];
  const failures = [];

  for (const id of targets) {
    console.log(`\n[${pad(id)}] 第 ${id} 篇`);
    try {
      const r = ZHIHU_DIRECT[id] ? await fetchDirect(id) : await fetchWithMirror(id);

      const title = extractTitle(r.primary);
      const chars = countCleanChars(r.primary);
      const images = countImages(r.primary);

      const meta = {
        article: id,
        title,
        source: r.primarySource,
        sourceUrl: r.primaryUrl,
        bilibiliUrl: r.biliUrl,
        cleanChars: chars,
        images,
        fetchedAt: new Date().toISOString(),
      };

      await writeFile(join(RAW_DIR, `${pad(id)}.md`), frontmatter(meta) + r.primary, 'utf8');

      if (r.fallback) {
        await writeFile(
          join(RAW_DIR, `${pad(id)}.bilibili.md`),
          frontmatter({ article: id, source: 'bilibili', sourceUrl: r.biliUrl, note: '備援對照用' }) + r.fallback,
          'utf8',
        );
      }

      console.log(`   ✓ ${r.primarySource}｜${chars} 字｜${images} 圖｜${title}`);
      summary.push({ id, source: r.primarySource, chars, images, title });
    } catch (err) {
      console.error(`   ✗ 失敗：${err.message}`);
      failures.push({ id, error: err.message });
    }

    await sleep(THROTTLE_MS);
  }

  console.log('\n' + '='.repeat(70));
  console.log(`成功 ${summary.length} 篇，失敗 ${failures.length} 篇`);
  console.log(`知乎 ${summary.filter((s) => s.source === 'zhihu').length} 篇，` +
              `bilibili ${summary.filter((s) => s.source === 'bilibili').length} 篇`);
  console.log(`合計 ${summary.reduce((a, s) => a + s.chars, 0)} 字、` +
              `${summary.reduce((a, s) => a + s.images, 0)} 張圖`);
  if (failures.length) {
    console.log('\n失敗清單（可用 --only 重跑）：');
    failures.forEach((f) => console.log(`  第 ${f.id} 篇：${f.error}`));
    process.exitCode = 1;
  }
}

main();
