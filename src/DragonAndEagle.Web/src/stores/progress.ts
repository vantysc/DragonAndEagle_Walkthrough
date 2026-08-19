import { defineStore } from 'pinia'
import { computed, reactive, ref, shallowRef, watch } from 'vue'
import {
  fetchPlan,
  fetchVocabulary,
  type PlanResponse,
  type PlayerStateRequest,
  type Vocabulary,
} from '@/api/plan'
import { hydratePlan, loadGuideData } from '@/lib/guideData'

export const SAVE_KEY = 'dragon-and-eagle:progress'

/** 勾完之後留下的紀錄。連標題一起存，取消勾選時不必再去問一次 API。 */
export interface CompletedEntry {
  id: string
  title: string
  order: number
}

export interface SaveFile {
  playthrough: number
  origin: string | null
  routes: string[]
  /** 分歧上選到的結果，值是選項的 `unlocks`，例如「木晚風告白」。 */
  unlocks: string[]
  /** 只放填過的屬性。 */
  stats: Record<string, number>
  completed: CompletedEntry[]
}

const blank = (): SaveFile => ({
  playthrough: 1,
  origin: null,
  routes: [],
  unlocks: [],
  stats: {},
  completed: [],
})

/**
 * 讀存檔。
 *
 * 每一欄都自己驗過型別：這是使用者本機的 localStorage，可能是上一版的格式，也可能被
 * 手動改壞。存檔讀不出來頂多重勾一次，讓整頁開不起來就沒得救了。
 */
function readSave(): SaveFile {
  try {
    const raw = localStorage.getItem(SAVE_KEY)
    if (!raw) return blank()

    const parsed: unknown = JSON.parse(raw)
    if (typeof parsed !== 'object' || parsed === null) return blank()

    const save = parsed as Partial<Record<keyof SaveFile, unknown>>

    return {
      playthrough:
        typeof save.playthrough === 'number' && save.playthrough >= 1
          ? Math.trunc(save.playthrough)
          : 1,
      origin: typeof save.origin === 'string' ? save.origin : null,
      routes: Array.isArray(save.routes) ? save.routes.filter((r) => typeof r === 'string') : [],
      unlocks: Array.isArray(save.unlocks)
        ? save.unlocks.filter((u) => typeof u === 'string')
        : [],
      stats: readStats(save.stats),
      completed: Array.isArray(save.completed) ? save.completed.filter(isEntry) : [],
    }
  } catch {
    return blank()
  }
}

function readStats(value: unknown): Record<string, number> {
  if (typeof value !== 'object' || value === null) return {}

  return Object.fromEntries(
    Object.entries(value).filter(([, v]) => typeof v === 'number' && Number.isFinite(v)),
  )
}

function isEntry(value: unknown): value is CompletedEntry {
  const entry = value as CompletedEntry

  return (
    typeof entry?.id === 'string' &&
    typeof entry.title === 'string' &&
    typeof entry.order === 'number'
  )
}

/**
 * 一份存檔，加上規則引擎對它的回答。
 *
 * 存檔是唯一的真相，計畫都是算出來的：存檔一改就重問一次 `/api/plan`，不在前端複製
 * 任何一條規則。不做帳號也不做資料庫——這是單機工具，離線可用比跨裝置同步重要。
 */
export const useProgressStore = defineStore('progress', () => {
  const save = reactive(readSave())

  const plan = shallowRef<PlanResponse | undefined>()
  const vocabulary = shallowRef<Vocabulary | undefined>()
  const error = ref<string | undefined>()
  const saveError = ref<string | undefined>()
  const pending = ref(false)

  const completedIds = computed(() => new Set(save.completed.map((c) => c.id)))

  /** 最近做的排前面。剛勾錯的那件事要一眼看得到才收得回來。 */
  const completed = computed(() => [...save.completed].reverse())

  /** 待辦與等候區合起來的那一份。兩袋只差在呈現，「有哪些事」是同一件事。 */
  const planned = computed(() => [
    ...(plan.value?.upcoming ?? []),
    ...(plan.value?.deferred ?? []),
  ])

  /**
   * 表單要列出哪些屬性。
   *
   * 不寫死清單：攻略資料是外部 JSON，多一個屬性不該要改前端。沒填的屬性後端會回
   * `Unknown` 並附上屬性名稱，照著問就行。已經填過的一律保留——那件事做完之後它會
   * 從待辦消失，欄位不該跟著不見。
   *
   * 等候區的事件一定要算進來：它們正是因為條件沒到才在那裡，欄位不出現的話，玩家
   * 根本填不了那個數字，「條件到了自己浮上來」就永遠不會發生。配裝的條件同理。
   */
  const statFields = computed(() => {
    const asked = [...planned.value, ...(plan.value?.loadout ?? [])].flatMap((p) =>
      p.requirements.checks.map((c) => c.requirement.stat),
    )

    return [...new Set(['道德', ...Object.keys(save.stats), ...asked])]
  })

  /** 計畫裡出現過的事件。被排除的也算——那些正是玩家最想知道自己錯過了什麼的。 */
  const eventsInPlan = computed(() => [
    ...planned.value.map((p) => p.event),
    ...(plan.value?.excluded ?? []).map((e) => e.event),
  ])

  /**
   * 事件 id → 標題。
   *
   * 選項會說「選了這個就做不到 a05-55」，光顯示 id 沒人看得懂。已完成的也查得到——
   * 存檔本來就記著標題。
   */
  const eventTitles = computed(() => {
    const titles: Record<string, string> = {}
    for (const c of save.completed) titles[c.id] = c.title
    for (const e of eventsInPlan.value) titles[e.id] = e.title
    return titles
  })

  /**
   * 存檔設定要列出哪些路線與出身。
   *
   * 來源是後端的詞彙表，不是計畫裡的事件——照事件反推的話，某條路線的專屬事件全部做完
   * 之後選項就會從表單上消失。存檔裡已經勾過的一律保留在後面，就算那個名字後來從詞彙表
   * 拿掉了，玩家也還看得到自己勾過什麼。
   */
  const knownRoutes = computed(() => [
    ...new Set([...(vocabulary.value?.routes ?? []), ...save.routes]),
  ])

  const knownOrigins = computed(() => [
    ...new Set([...(vocabulary.value?.origins ?? []), ...(save.origin ? [save.origin] : [])]),
  ])

  /**
   * 表單要列出哪些分歧。
   *
   * 從資料反推，不另建字彙表：只有兩個以上選項的事件才是真的分歧，取那些選項的
   * `unlocks`——跟 `statFields` 同一個套路，之後每一篇新增的分歧都會自己出現。
   * 已經勾過的一律保留在後面：那件事做完之後會從待辦消失，選項不該跟著不見。
   */
  const knownUnlocks = computed(() => {
    const offered = eventsInPlan.value
      .filter((e) => e.choices.length >= 2)
      .flatMap((e) => e.choices.flatMap((c) => c.unlocks))

    return [...new Set([...offered, ...save.unlocks])]
  })

  function toRequest(): PlayerStateRequest {
    return {
      playthrough: save.playthrough,
      origin: save.origin,
      routes: [...save.routes],
      unlocks: [...save.unlocks],
      stats: { ...save.stats },
      completedEventIds: save.completed.map((c) => c.id),
    }
  }

  // 連點幾個勾時，先發的請求可能後回來。只認最後一次的結果。
  let latest = 0

  async function refresh(): Promise<void> {
    const ticket = ++latest
    pending.value = true
    error.value = undefined

    try {
      // 計畫只回 id，內容那包另外拿——它整個部署期間不變，所以只有第一次是真的請求
      const [wire, data] = await Promise.all([fetchPlan(toRequest()), loadGuideData()])
      if (ticket !== latest) return
      plan.value = hydratePlan(wire, data)
    } catch (e) {
      if (ticket !== latest) return
      error.value = e instanceof Error ? e.message : String(e)
    } finally {
      if (ticket === latest) pending.value = false
    }
  }

  function persist(): void {
    try {
      localStorage.setItem(SAVE_KEY, JSON.stringify(save))
      saveError.value = undefined
    } catch (e) {
      // 這頁唯一的價值就是幫人記住進度，存不起來一定要講
      saveError.value = e instanceof Error ? e.message : String(e)
    }
  }

  // 存檔一動就存回去並重問一次。watcher 預設在 tick 結束才跑，所以連改好幾欄只會打一次 API。
  watch(save, () => {
    persist()
    void refresh()
  })

  // 詞彙表是靜態的，抓一次就夠；之後存檔再怎麼改都只重問計畫。
  async function loadVocabulary(): Promise<void> {
    try {
      vocabulary.value = await fetchVocabulary()
    } catch {
      // 它只是把存檔設定的選項列出來，抓不到就退回存檔裡已經勾過的那些，不值得擋住整頁
    }
  }

  let started: Promise<void> | undefined

  /** 進頁面時問第一次。多個元件同時要也只打一次。 */
  function load(): Promise<void> {
    started ??= Promise.all([refresh(), loadVocabulary()]).then(() => undefined)
    return started
  }

  const isCompleted = (id: string) => completedIds.value.has(id)

  /** 勾與取消勾同一個入口：待辦清單跟已完成清單按的是同一顆鈕。 */
  function toggleCompleted(event: CompletedEntry): void {
    const at = save.completed.findIndex((c) => c.id === event.id)

    if (at >= 0) {
      save.completed.splice(at, 1)
      return
    }

    // 照攻略順序插進去，存檔本身就看得懂，不是一串點擊紀錄
    const { id, title, order } = event
    const before = save.completed.findIndex((c) => c.order > order)
    save.completed.splice(before < 0 ? save.completed.length : before, 0, { id, title, order })
  }

  /** 傳 `undefined` 代表沒填——不要傳 0 代替，後端把兩者分得很開。 */
  function setStat(name: string, value: number | undefined): void {
    if (value === undefined) delete save.stats[name]
    else save.stats[name] = value
  }

  function toggleRoute(name: string): void {
    const at = save.routes.indexOf(name)
    if (at >= 0) save.routes.splice(at, 1)
    else save.routes.push(name)
  }

  function toggleUnlock(name: string): void {
    const at = save.unlocks.indexOf(name)
    if (at >= 0) save.unlocks.splice(at, 1)
    else save.unlocks.push(name)
  }

  const setOrigin = (origin: string | null) => void (save.origin = origin)
  const setPlaythrough = (n: number) => void (save.playthrough = Math.max(1, Math.trunc(n)))

  function reset(): void {
    Object.assign(save, blank())
  }

  return {
    save,
    plan,
    error,
    saveError,
    pending,
    completed,
    statFields,
    eventTitles,
    knownRoutes,
    knownOrigins,
    knownUnlocks,
    load,
    refresh,
    isCompleted,
    toggleCompleted,
    setStat,
    toggleRoute,
    toggleUnlock,
    setOrigin,
    setPlaythrough,
    reset,
  }
})
