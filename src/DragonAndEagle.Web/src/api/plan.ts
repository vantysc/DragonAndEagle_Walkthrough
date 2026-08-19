import { getJson, postJson } from './http'

/*
 * 這裡是 C# 那邊 Contracts/ 與 Rules/ 的鏡像。手抄的，沒有自動產生——
 * 端點只有一個，欄位改動時 vue-tsc 會在用到的地方就地報錯，不值得為此架 codegen。
 *
 * 有兩個對應規則要記住：
 *   1. 列舉走字串（Program.cs 的 JsonStringEnumConverter），所以是 'Met' 不是 0。
 *   2. C# 的 `int?` / `string?` 序列化成 null，不是 undefined。
 */

/*
 * 選項的「後果」分三種欄位，別混著看：
 *   route        —— 選了就走上這條路線
 *   locksEvents  —— 選了就做不到的其他事件，是事件 id
 *   unlocks/locks —— 拿得到與拿不到的東西（隊友、武功、道具、特性）
 */
export interface GuideChoice {
  text: string
  /** 選了之後屬性的增減，例如 `{ "道德": -1 }`。 */
  effects: Record<string, number>
  /** 選了就走上這條路線；null 代表這個選項跟路線無關。 */
  route: string | null
  /** 選了就做不到的其他事件的 id。 */
  locksEvents: string[]
  unlocks: string[]
  locks: string[]
  note: string | null
  recommended: boolean
}

/*
 * 事件的份量。列舉的名字就是後端 JSON 裡的中文字（見 GuideDataLoader 的
 * JsonStringEnumConverter），所以這裡不是 'Decision' 而是 '決策'。
 *
 * 決策／取得／數值 是待辦的主體；瑣事與開局收起來；回訪由後端的 placement 決定去處。
 */
export type EventKind = '決策' | '取得' | '數值' | '回訪' | '開局' | '瑣事'

export interface GuideEvent {
  id: string
  article: number
  region: string
  location: string
  title: string
  kind: EventKind
  order: number
  requires: string[]
  choices: GuideChoice[]
  moralityAfter: number | null
  warning: string | null
  note: string | null
  missable: boolean
  routes: string[]
  requiresNewGamePlus: boolean
  originExclusive: string | null
  images: string[]
}

export type RequirementOperator = 'AtLeast' | 'AtMost' | 'GreaterThan' | 'LessThan' | 'EqualTo'

export interface Requirement {
  stat: string
  operator: RequirementOperator
  value: number
}

/** `Unknown` 是「玩家還沒填這個屬性」，跟沒達成不一樣。 */
export type RequirementStatus = 'Met' | 'Unmet' | 'Unknown'

export interface RequirementCheck {
  requirement: Requirement
  status: RequirementStatus
  actual: number | null
  gap: number
  /** 後端算好的說明，例如「需要 輕功≥30，目前 12（差 18）」。前端照著顯示就好。 */
  message: string
}

export interface RequirementOutcome {
  checks: RequirementCheck[]
  isMet: boolean
  /** 擋住這件事的條件。全部達成時是空陣列。 */
  blocking: RequirementCheck[]
}

/**
 * 這件事該擺在待辦的哪一段。
 *
 * `Revisit` 是「條件本來不夠，現在夠了」——玩家早就走過那裡，站要主動把它撿回來，
 * 不然沒有人記得自己在哪個臺階前面卡過輕功。
 */
export type PlanPlacement = 'Todo' | 'Revisit' | 'WaitingOnRequirement' | 'Remember'

/*
 * 底下成對出現的 `XxxRef` 與 `Xxx`：前者是 `/api/plan` 真正回來的東西（只有 id），
 * 後者是接上內容之後的樣子。計畫本身不夾事件內容——同一則事件本來會在五袋裡各一份
 * 完整拷貝，而這支是 POST、每勾一件事就重來一次，快取不了。內容改走可快取的
 * `GET /api/events` 與 `/api/loadout`，由 `lib/guideData.ts` 接起來。
 */

export interface PlannedEventRef {
  eventId: string
  requirements: RequirementOutcome
  placement: PlanPlacement
}

export interface PlannedEvent {
  event: GuideEvent
  requirements: RequirementOutcome
  placement: PlanPlacement
}

export type ExclusionReason = 'NewGamePlusOnly' | 'OriginMismatch' | 'RouteMismatch'

export interface ExcludedEventRef {
  eventId: string
  reason: ExclusionReason
  message: string
}

export interface ExcludedEvent {
  event: GuideEvent
  reason: ExclusionReason
  message: string
}

export interface ProgressPosition {
  order: number
  region: string
}

export interface MissableRefs {
  overdue: string[]
  pendingInRegion: string[]
}

export interface MissableReport {
  /** 已經走過頭、但還沒做的錯過型事件。 */
  overdue: GuideEvent[]
  /** 還在目前地區、離開前該清掉的。 */
  pendingInRegion: GuideEvent[]
}

/**
 * 走了某個分歧的人適用的另一組目標。
 *
 * 例：南婆那題選冷漠換木妹子告白，整條道德往下差 1，後面幾個檢查點該對的是低的那組。
 */
export interface MoralityVariant {
  /** 對應選項的 `unlocks` 之一，例如「木晚風告白」。 */
  whenUnlocked: string
  target: string
  /** 沒寫就沿用檢查點原本的說明。 */
  reason: string | null
}

export interface MoralityCheckpoint {
  id: string
  label: string
  order: number
  target: string
  reason: string | null
  remedyWhenTooHigh: string | null
  remedyWhenTooLow: string | null
  /**
   * 後端回來時這裡一律是空的——它已經照玩家勾的分歧把 `target` 換好了。
   * 留著型別是因為 `/api/plan` 以外的地方（之後的搜尋）拿得到原始資料。
   */
  variants: MoralityVariant[]
}

export type MoralityDirection = 'OnTarget' | 'NeedsLower' | 'NeedsHigher' | 'Unknown'

export interface MoralityCheckpointStatus {
  checkpoint: MoralityCheckpoint
  status: RequirementStatus
  actual: number | null
  gap: number
  direction: MoralityDirection
  /** 後端算好的說明，偏離時會接上攻略提供的補救方式。 */
  advice: string
}

export interface MoralityReport {
  currentMorality: number | null
  checkpoints: MoralityCheckpointStatus[]
  /** 目前位置之後的第一個檢查點。已經走完全部時是 null。 */
  next: MoralityCheckpointStatus | null
}

export type LoadoutCategory = '武功' | '心法' | '裝備' | '特性' | '食譜'

/** 一件「該學／該穿／該吃」的東西。來自 Data/loadout.json，不吃存檔。 */
export interface LoadoutItem {
  id: string
  category: LoadoutCategory
  /** 取得處的事件 id，連得回原文那一篇。 */
  fromEvent: string
  /** 附帶的特性與效果，例如「七星劍意：劍法傷害 +10、攻擊 +5%」。 */
  trait: string | null
  requires: string[]
  /** 空的代表不分路線都適用。 */
  routes: string[]
  advice: string
  /** 是否進 /loadout 的終局推薦表。過渡期的東西是 false。 */
  endgame: boolean
}

/**
 * 配裝表的一列，來自 `GET /api/loadout`。
 *
 * 只夾標題與篇號而不是整則事件——這一頁只要「出自哪裡、連到哪一篇」，塞整棵選項樹
 * 會讓這支端點肥好幾倍。要完整事件的是 `/plan` 那邊的 `LoadoutAdvice`。
 */
export interface LoadoutEntry {
  item: LoadoutItem
  sourceTitle: string
  sourceArticle: number
}

export interface LoadoutAdviceRef {
  itemId: string
  sourceEventId: string
  requirements: RequirementOutcome
  obtained: boolean
}

/** 配裝項目 + 「你走到了沒、拿到了沒、用得上沒」。 */
export interface LoadoutAdvice {
  item: LoadoutItem
  source: GuideEvent
  requirements: RequirementOutcome
  /** 取得處那則事件勾掉了沒。勾了但條件沒過，就是「拿到了還不能用」。 */
  obtained: boolean
}

/** `/api/plan` 回來的原樣：五袋都只有 id。 */
export interface PlanResponseWire {
  position: ProgressPosition
  upcoming: PlannedEventRef[]
  deferred: PlannedEventRef[]
  excluded: ExcludedEventRef[]
  missables: MissableRefs
  morality: MoralityReport
  loadout: LoadoutAdviceRef[]
}

/** 接上內容之後的計畫。畫面上用的是這個形狀。 */
export interface PlanResponse {
  position: ProgressPosition
  upcoming: PlannedEvent[]
  /** 條件還沒到、或只能記著等之後回頭的。跟 upcoming 分兩袋是因為呈現差很多。 */
  deferred: PlannedEvent[]
  excluded: ExcludedEvent[]
  missables: MissableReport
  morality: MoralityReport
  loadout: LoadoutAdvice[]
}

export interface PlayerStateRequest {
  playthrough: number
  origin: string | null
  routes: string[]
  /** 只放填過的屬性。填 0 是「這個屬性是 0」，跟沒填不一樣。 */
  stats: Record<string, number>
  completedEventIds: string[]
  /**
   * 在分歧上選到的結果，值就是選項的 `unlocks`。
   *
   * 不從 `completedEventIds` 推：一個決策事件的兩個選項是同一則事件，勾了只代表做過，
   * 看不出當初選的是哪一個。目前只餵道德檢查點的變體，不參與事件過濾——那是 `routes`。
   */
  unlocks: string[]
}

/** 路線與出身的完整清單，來自 Data/vocabulary.json。存檔設定的選項就是這個。 */
export interface Vocabulary {
  routes: string[]
  origins: string[]
}

export const fetchPlan = (state: PlayerStateRequest) =>
  postJson<PlanResponseWire>('/api/plan', state)

/** 全部事件。內容整包不變，帶 ETag，所以第二次之後只吃 304。 */
export const fetchEvents = () => getJson<GuideEvent[]>('/api/events')

export const fetchVocabulary = () => getJson<Vocabulary>('/api/vocabulary')

/** 整份配裝表。/loadout 頁用的，不吃存檔所以是 GET。 */
export const fetchLoadout = () => getJson<LoadoutEntry[]>('/api/loadout')
