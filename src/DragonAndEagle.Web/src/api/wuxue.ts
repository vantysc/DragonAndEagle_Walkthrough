import { getJson } from './http'
import type { Requirement } from './plan'

/*
 * Models/WuxueEntry.cs 與 Contracts/WuxueContracts.cs 的鏡像，手抄的，規則同 api/plan.ts：
 * 列舉走字串、C# 的 `int?` / `string?` 是 null 不是 undefined。
 */

/** 小類。順序就是原表封面總表的順序，也是篩選列上按鈕的順序。 */
export type WuxueCategory =
  | '劍法'
  | '刀法'
  | '棍法'
  | '拳掌'
  | '指法'
  | '特殊'
  | '音律'
  | '暗器'
  | '功法'
  | '絕學'

/** 圖鑑裡的一部武學，對應原表的一列。 */
export interface WuxueEntry {
  id: string
  category: WuxueCategory
  /** 出自原表第幾頁（1–27）。也是這一頁的預設排序。 */
  page: number
  /** 1–10，不是五顆星滿分。未實裝那幾部是 null。 */
  stars: number | null
  /**
   * 威力倍率。
   *
   * `0` 是原表寫的實值（心法、絕學多半如此），`null` 才是「不知道」——畫面上兩者都顯示
   * 「—」，但不能在這裡折成同一個值，不然排序會把心法排到未實裝那堆裡去。
   */
  power: number | null
  /** 【條件】原文照登。拆好的兩堆在 WuxueRow 上，這裡留著是為了「一欄不漏」。 */
  requires: string[]
  bonus: string | null
  range: string | null
  trait: string | null
  effect: string | null
  /** 【獲取】整段原文。未實裝的寫「主角無法獲取」。 */
  source: string
  implemented: boolean
}

/**
 * 圖鑑上的一列。
 *
 * `stats` 與 `notes` 是後端把 `entry.requires` 拆成的兩堆：解析得出來的數值門檻，和
 * 「特性·佛家根基」這種沒有數值的前提。前端不必再寫一份 Requirement 剖析器，
 * 「目前可學」只拿 `stats` 去比。
 */
export interface WuxueRow {
  entry: WuxueEntry
  stats: Requirement[]
  notes: string[]
  /** id 出現在配裝表裡。沒有這個標不代表「不推薦」——配裝表只是一份終局策展清單。 */
  recommended: boolean
}

/** 整份圖鑑。約 300 KB，但整包不變、帶 ETag，第二次之後只吃 304。 */
export const fetchWuxue = () => getJson<WuxueRow[]>('/api/wuxue')
