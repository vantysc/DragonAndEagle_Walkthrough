// 把 22 篇原文引用的約 1,100 張知乎圖片抓到本地。
//
// 為什麼要落地：攻略幾乎每個事件都配一張截圖，是「這個選項長什麼樣」的唯一憑據；
// 直接熱連 zhimg.com 一旦對方擋 referer 或砍圖，整站的圖就全空了。
//
// 產出：
//   src/DragonAndEagle.Api/wwwroot/img/NN/###.jpg
//   sources/images.json   原始網址 → 本地路徑，供轉繁時改寫連結
//
// 可重跑：已存在且非空的檔案會跳過，中斷後直接再執行即可續傳。
//
// 用法：node tools/download-images.mjs [--only 3,7]

import { readFile, writeFile, mkdir, stat } from 'node:fs/promises';
import { join, dirname } from 'node:path';
import { fileURLToPath } from 'node:url';
import { ARTICLE_IDS, pad } from './sources.mjs';
import { sleep } from './lib/fetcher.mjs';

const ROOT = join(dirname(fileURLToPath(import.meta.url)), '..');
const RAW_DIR = join(ROOT, 'sources', 'raw');
const IMG_DIR = join(ROOT, 'src', 'DragonAndEagle.Api', 'wwwroot', 'img');
const MANIFEST = join(ROOT, 'sources', 'images.json');

const CONCURRENCY = 6;
const RETRIES = 4;

// 知乎圖床會擋沒有 referer 的請求
const HEADERS = {
  'User-Agent': 'Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0 Safari/537.36',
  Referer: 'https://www.zhihu.com/',
  Accept: 'image/avif,image/webp,image/apng,image/*,*/*;q=0.8',
};

/** 依出現順序抽出圖片網址，並在同一篇內去重（同張圖重複引用時共用一個檔）。 */
function extractImageUrls(markdown) {
  const urls = [];
  const seen = new Set();
  const re = /!\[[^\]]*\]\((https?:\/\/[^)\s]+)\)/g;
  let m;
  while ((m = re.exec(markdown)) !== null) {
    const url = m[1];
    if (!seen.has(url)) {
      seen.add(url);
      urls.push(url);
    }
  }
  return urls;
}

function extensionOf(url) {
  const ext = url.match(/\.(jpe?g|png|gif|webp|bmp)(?:[?#]|$)/i)?.[1]?.toLowerCase();
  return ext === 'jpeg' ? 'jpg' : (ext ?? 'jpg');
}

async function alreadyDownloaded(path) {
  try {
    return (await stat(path)).size > 0;
  } catch {
    return false;
  }
}

async function downloadOne(url, absPath) {
  let lastError;

  for (let attempt = 1; attempt <= RETRIES; attempt++) {
    try {
      const controller = new AbortController();
      const timer = setTimeout(() => controller.abort(), 60000);

      const res = await fetch(url, { headers: HEADERS, signal: controller.signal })
        .finally(() => clearTimeout(timer));

      if (!res.ok) throw new Error(`HTTP ${res.status}`);

      const buf = Buffer.from(await res.arrayBuffer());
      // 被擋時對方會回一張很小的佔位圖或錯誤頁，用大小當健全性檢查
      if (buf.length < 1024) throw new Error(`回應僅 ${buf.length} bytes，疑似佔位圖`);

      await writeFile(absPath, buf);
      return buf.length;
    } catch (err) {
      lastError = err;
      if (attempt < RETRIES) await sleep(1500 * attempt);
    }
  }

  throw new Error(lastError?.message ?? '未知錯誤');
}

/** 固定大小的工作池，避免一次對圖床開上千條連線。 */
async function runPool(jobs, worker) {
  let cursor = 0;
  const runners = Array.from({ length: Math.min(CONCURRENCY, jobs.length) }, async () => {
    while (cursor < jobs.length) {
      const job = jobs[cursor++];
      await worker(job);
    }
  });
  await Promise.all(runners);
}

async function main() {
  const onlyArg = process.argv.indexOf('--only');
  const targets = onlyArg !== -1
    ? process.argv[onlyArg + 1].split(',').map(Number)
    : ARTICLE_IDS;

  const manifest = {};
  let totalBytes = 0;
  let downloaded = 0;
  let skipped = 0;
  const failures = [];

  for (const id of targets) {
    const nn = pad(id);
    const markdown = await readFile(join(RAW_DIR, `${nn}.md`), 'utf8');
    const urls = extractImageUrls(markdown);

    await mkdir(join(IMG_DIR, nn), { recursive: true });

    const jobs = urls.map((url, i) => {
      const file = `${String(i + 1).padStart(3, '0')}.${extensionOf(url)}`;
      return { url, file, absPath: join(IMG_DIR, nn, file), rel: `img/${nn}/${file}` };
    });

    manifest[nn] = Object.fromEntries(jobs.map((j) => [j.url, j.rel]));

    let ok = 0;
    let miss = 0;
    await runPool(jobs, async (job) => {
      if (await alreadyDownloaded(job.absPath)) {
        skipped++;
        ok++;
        return;
      }
      try {
        // 不可寫成 totalBytes += await …：+= 會在 await 前就取走舊值，
        // 並行的其他 worker 在這期間的累加會被覆蓋掉
        const bytes = await downloadOne(job.url, job.absPath);
        totalBytes += bytes;
        downloaded++;
        ok++;
      } catch (err) {
        miss++;
        failures.push({ article: id, url: job.url, error: err.message });
      }
    });

    console.log(`[${nn}] ${ok}/${jobs.length} 張${miss ? `（失敗 ${miss}）` : ''}`);
  }

  await writeFile(MANIFEST, JSON.stringify(manifest, null, 2), 'utf8');

  console.log('\n' + '='.repeat(70));
  console.log(`新下載 ${downloaded} 張、沿用既有 ${skipped} 張，共 ${(totalBytes / 1024 / 1024).toFixed(1)} MB`);
  console.log(`對照表：${MANIFEST}`);

  if (failures.length) {
    console.log(`\n失敗 ${failures.length} 張（可用 --only 重跑該篇）：`);
    failures.slice(0, 20).forEach((f) => console.log(`  第 ${f.article} 篇 ${f.error}｜${f.url}`));
    if (failures.length > 20) console.log(`  …另有 ${failures.length - 20} 張`);
    process.exitCode = 1;
  }
}

main();
