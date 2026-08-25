import { getJson } from './http'
import type { LoadoutEntry } from './plan'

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
}

/**
 * 全站搜尋：22 篇原文，加上整份配裝表。
 *
 * 空字串照樣送得出去，後端會回空的兩袋而不是 400——輸入框清空就是那個狀態。
 */
export const searchGuide = (q: string) =>
  getJson<SearchResponse>(`/api/search?q=${encodeURIComponent(q)}`)
