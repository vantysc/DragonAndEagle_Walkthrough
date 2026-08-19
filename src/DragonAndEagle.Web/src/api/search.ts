import { getJson } from './http'
import type { GuideEvent, LoadoutEntry } from './plan'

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
  events: GuideEvent[]
  loadout: LoadoutEntry[]
}

/**
 * 全站搜尋：22 篇原文、全部事件、全部配裝。
 *
 * 空字串照樣送得出去，後端會回空的三袋而不是 400——輸入框清空就是那個狀態。
 */
export const searchGuide = (q: string) =>
  getJson<SearchResponse>(`/api/search?q=${encodeURIComponent(q)}`)
