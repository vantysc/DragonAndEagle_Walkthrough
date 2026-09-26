import { getJson } from './http'

/*
 * Models/CompanionEntry.cs、Rules/CompanionCatalog.cs 與 Contracts/CompanionContracts.cs 的鏡像，
 * 手抄的，規則同 api/plan.ts：C# 的 `int?` / `string?` 是 null 不是 undefined。
 */

/** 【特性】的一項，例如「進退有道：擊殺敵人後額外移動1次」。 */
export interface CompanionTrait {
  name: string
  effect: string
}

/** 【武功】的一項。名字照原表寫，不對齊武學圖鑑，所以不連到 `/wuxue`。 */
export interface CompanionSkill {
  /** 1–10。原表沒寫是 null。 */
  stars: number | null
  name: string
  note: string | null
}

/** 站上攻略明講好用的那一句。`event` 是事件 id，解析好的出處在 CompanionRow 上。 */
export interface CompanionRecommend {
  quote: string
  event: string
}

/** 隊友名冊上的一名，對應 TapTap〈隊友篇〉某張表的一列。 */
export interface CompanionEntry {
  /** 圖鑑的寫法，同時當識別碼。 */
  id: string
  /** 名字上面那行稱號，例如「江南鬼手」。 */
  title: string | null
  /** 站上原文用過的其他叫法。姓名框與搜尋都吃這欄。 */
  aliases: string[]
  /** 出自第幾張表（1–15），與 `row` 一起就是原表的順序。 */
  page: number
  row: number
  /** 跨線的人會列好幾條。 */
  routes: string[]
  /** 遊戲內圖鑑沒收，但招得到。 */
  outsideCodex: boolean
  /** 存字串：原表有「？」與「100+」。 */
  age: string | null
  stance: string | null
  identity: string | null
  bio: string | null
  /**
   * 入隊時的數值與技藝，照原表的順序與用字。
   *
   * 後端的字典照寫入順序輸出，key 又都是中文，JS 物件會照原樣保留那個順序——
   * 所以 `Object.entries` 拿到的就是原表的順序，不必另外排。
   */
  stats: Record<string, number>
  statsNote: string | null
  traits: CompanionTrait[]
  /** 沒有特性時原表寫的那句，例如「無戰鬥特性」。 */
  traitsNote: string | null
  wuxue: CompanionSkill[]
  wuxueNote: string | null
  /** 【入隊】整段原文照登。招不到的人這欄寫的是圖鑑怎麼解鎖。 */
  join: string
  note: string | null
  recruitable: boolean
  leaves: boolean
  filler: boolean
  recommend: CompanionRecommend | null
  /** 入隊或歸隊的 unlock。解析好落在哪幾則事件的，在 CompanionRow.joins。 */
  joins: string[]
  /** 相對路徑，例如 `img/companions/10-1.jpg`。由 page 與 row 算出來，前端要自己補開頭的 `/`。 */
  portrait: string
}

/** 入隊或歸隊的一個 unlock，落在哪一則事件上。 */
export interface CompanionJoin {
  unlock: string
  eventId: string
  eventTitle: string
  article: number
  /**
   * 那則事件有別的選項給不到它。
   *
   * 落在分歧上的要看玩家在進度追蹤裡記下的選擇（`save.unlocks`）；每個選項都給得到的，
   * 勾了完成就等於拿到。
   */
  branch: boolean
}

/** 攻略推薦那句引文，連同它出自哪一則事件、在第幾篇。 */
export interface CompanionSource {
  quote: string
  eventId: string
  eventTitle: string
  article: number
}

/** 名冊上的一列：原表那一名，加上後端接回事件的兩樣東西。 */
export interface CompanionRow {
  entry: CompanionEntry
  /** 空的就是對不上任何事件，列表上永遠不會被算成已招募。 */
  joins: CompanionJoin[]
  recommend: CompanionSource | null
}

/** 整份名冊，100 名。整包不變、帶 ETag，第二次之後只吃 304。 */
export const fetchCompanions = () => getJson<CompanionRow[]>('/api/companions')
