import { getJson } from './http'
import type { LoadoutEntry } from './plan'
import type { WuxueRow } from './wuxue'

/** 原文裡的一段命中。`location` 是它上面最近的一個 `~地點` 標記。 */
export interface ArticleHit {
  article: number
  articleTitle: string
  location: string | null
  text: string
}

export interface SearchResponse {
  /** 後端原樣回送。零命中時要說得出搜的是什麼。 */
  query: string
  articles: ArticleHit[]
  loadout: LoadoutEntry[]
  wuxue: WuxueRow[]
}

/**
 * 全站搜尋：22 篇原文，加上整份配裝表與武學圖鑑。
 *
 * 分三袋的標準是「點下去會到哪一頁」——原文、`/loadout`、`/wuxue`。武學不併進配裝那袋：
 * 同一個名字在兩邊講的是兩件事（該不該帶 vs 幾星、什麼條件、去哪學），而且圖鑑有另外
 * 一百多部配裝根本沒收。
 *
 * 空字串照樣送得出去，後端會回空的三袋而不是 400——輸入框清空就是那個狀態。
 */
export const searchGuide = (q: string) =>
  getJson<SearchResponse>(`/api/search?q=${encodeURIComponent(q)}`)
