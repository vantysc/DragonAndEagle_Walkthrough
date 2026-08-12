import { marked } from 'marked'

/** 正文裡的地點標記，例如「~襄陽城」單獨一行。 */
const LOCATION = /^~(.+)$/gm

/** 正文裡的圖片路徑，例如 ![Image 1](img/01/001.jpg)。 */
const RELATIVE_IMAGE = /!\[([^\]]*)\]\(img\//g

export interface ArticleLocation {
  id: string
  text: string
}

/**
 * 同一篇裡的地點會重複（在襄陽城來回好幾趟），拿地點名當 id 會撞在一起，
 * 所以照出現順序編號。
 */
const locationId = (index: number) => `loc-${index}`

/**
 * 把繁體原文的 markdown 轉成 HTML。
 *
 * 交給 marked 之前先動兩個地方：
 *
 * 1. 圖片是相對路徑（`img/01/001.jpg`）。在 `/articles/1` 這種路由底下，瀏覽器會解析成
 *    `/articles/img/01/001.jpg`，整篇的圖都會裂掉，所以補成絕對路徑。
 * 2. 原文用「~襄陽城」單獨一行當地點分段。那是作者自己的寫法、不是 markdown 語法，
 *    照原樣渲染只會得到一段開頭多一個波浪號的內文；轉成標題才有得跳。
 */
export function toHtml(markdown: string): string {
  const prepared = markdown
    .replace(LOCATION, '## $1')
    .replace(RELATIVE_IMAGE, '![$1](/img/')

  const html = marked.parse(prepared, { async: false })

  // 原文本身一個 markdown 標題都沒有（有測試守著），所以輸出裡的 h2 全是上面那行換來的，
  // 照順序配 id 就對得回 locationsOf 給的清單。
  let index = 0

  return html
    .replace(/<h2>/g, () => `<h2 id="${locationId(index++)}">`)
    // 一篇最多 68 張圖，全部一次載會把手機流量吃光
    .replace(/<img /g, '<img loading="lazy" decoding="async" ')
}

/** 抽出正文裡的地點，供原文頁做章節跳轉。id 與 `toHtml` 產生的標題一致。 */
export function locationsOf(markdown: string): ArticleLocation[] {
  return [...markdown.matchAll(LOCATION)].map((match, index) => ({
    id: locationId(index),
    text: match[1].trim(),
  }))
}
