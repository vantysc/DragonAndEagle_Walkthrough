// r.jina.ai 讀取代理的共用抓取邏輯。
//
// 為什麼要走代理：bilibili 直接抓會回驗證碼頁，取不到正文。
// 知乎在請求密集時會間歇回 403，重試即可（第 21 篇實測如此）。

const READER = 'https://r.jina.ai/';

export const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

/**
 * 透過讀取代理取得頁面的 markdown 純文字。
 * 失敗時以指數退避重試，因為知乎的 403 是暫時性的。
 */
export async function fetchViaReader(url, { retries = 4, baseDelayMs = 3000, timeoutMs = 120000 } = {}) {
  let lastError;

  for (let attempt = 1; attempt <= retries; attempt++) {
    try {
      const controller = new AbortController();
      const timer = setTimeout(() => controller.abort(), timeoutMs);

      const res = await fetch(READER + url, {
        signal: controller.signal,
        headers: { 'User-Agent': 'DragonAndEagle-Walkthrough/1.0 (personal guide archival)' },
      }).finally(() => clearTimeout(timer));

      if (!res.ok) throw new Error(`HTTP ${res.status}`);

      const text = await res.text();

      // 代理取得空殼頁時會把錯誤寫進正文，內容檢查比 HTTP 狀態碼可靠
      if (/Warning: Target URL returned error 4\d\d/.test(text) || text.length < 500) {
        throw new Error('讀取代理回傳空殼或錯誤頁');
      }

      return text;
    } catch (err) {
      lastError = err;
      if (attempt < retries) {
        const delay = baseDelayMs * attempt;
        console.log(`      重試 ${attempt}/${retries - 1}（${err.message}），等待 ${delay / 1000}s`);
        await sleep(delay);
      }
    }
  }

  throw new Error(`抓取失敗 ${url}：${lastError?.message}`);
}

export function extractTitle(markdown) {
  return markdown.match(/^Title:\s*(.+)$/m)?.[1]?.trim() ?? '';
}

/** 作者在每篇 bilibili 文章開頭都會貼自己的知乎鏡像連結。 */
export function extractZhihuMirror(markdown) {
  return markdown.match(/https:\/\/zhuanlan\.zhihu\.com\/p\/\d+/)?.[0] ?? null;
}

/** 去掉圖片、連結與裸網址後的字數，用來比較兩個來源誰的正文比較完整。 */
export function countCleanChars(markdown) {
  return markdown
    .replace(/!\[[^\]]*\]\([^)]*\)/g, '')
    .replace(/\[([^\]]*)\]\([^)]*\)/g, '$1')
    .replace(/https?:\/\/\S+/g, '')
    .length;
}

export function countImages(markdown) {
  return (markdown.match(/!\[/g) ?? []).length;
}
