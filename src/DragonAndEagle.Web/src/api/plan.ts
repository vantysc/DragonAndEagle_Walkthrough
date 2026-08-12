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

export interface GuideEvent {
  id: string
  article: number
  region: string
  location: string
  title: string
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

export interface PlannedEvent {
  event: GuideEvent
  requirements: RequirementOutcome
}

export type ExclusionReason = 'NewGamePlusOnly' | 'OriginMismatch' | 'RouteMismatch'

export interface ExcludedEvent {
  event: GuideEvent
  reason: ExclusionReason
  message: string
}

export interface ProgressPosition {
  order: number
  region: string
}

export interface MissableReport {
  /** 已經走過頭、但還沒做的錯過型事件。 */
  overdue: GuideEvent[]
  /** 還在目前地區、離開前該清掉的。 */
  pendingInRegion: GuideEvent[]
}

export interface MoralityCheckpoint {
  id: string
  label: string
  order: number
  target: string
  reason: string | null
  remedyWhenTooHigh: string | null
  remedyWhenTooLow: string | null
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

export interface PlanResponse {
  position: ProgressPosition
  upcoming: PlannedEvent[]
  excluded: ExcludedEvent[]
  missables: MissableReport
  morality: MoralityReport
}

export interface PlayerStateRequest {
  playthrough: number
  origin: string | null
  routes: string[]
  /** 只放填過的屬性。填 0 是「這個屬性是 0」，跟沒填不一樣。 */
  stats: Record<string, number>
  completedEventIds: string[]
}

/** 路線與出身的完整清單，來自 Data/vocabulary.json。存檔設定的選項就是這個。 */
export interface Vocabulary {
  routes: string[]
  origins: string[]
}

export const fetchPlan = (state: PlayerStateRequest) =>
  postJson<PlanResponse>('/api/plan', state)

export const fetchVocabulary = () => getJson<Vocabulary>('/api/vocabulary')
