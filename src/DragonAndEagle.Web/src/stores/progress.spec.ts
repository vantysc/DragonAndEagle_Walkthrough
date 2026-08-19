import { flushPromises } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type {
  GuideChoice,
  GuideEvent,
  PlanResponse,
  PlayerStateRequest,
  RequirementCheck,
  Vocabulary,
} from '@/api/plan'
import { resetGuideData } from '@/lib/guideData'
import { splitPlan } from '@/lib/planFixture'
import { SAVE_KEY, useProgressStore } from './progress'

function anEvent(over: Partial<GuideEvent> = {}): GuideEvent {
  return {
    id: 'a01-01',
    article: 1,
    region: '荊襄',
    location: '襄陽城',
    title: '進城遇官兵',
    kind: '取得',
    order: 70,
    requires: [],
    choices: [],
    moralityAfter: null,
    warning: null,
    note: null,
    missable: false,
    routes: [],
    requiresNewGamePlus: false,
    originExclusive: null,
    images: [],
    ...over,
  }
}

function aChoice(over: Partial<GuideChoice> = {}): GuideChoice {
  return {
    text: '選冷漠',
    effects: {},
    route: null,
    locksEvents: [],
    unlocks: [],
    locks: [],
    note: null,
    recommended: false,
    ...over,
  }
}

function aPlan(over: Partial<PlanResponse> = {}): PlanResponse {
  return {
    position: { order: 0, region: '' },
    upcoming: [],
    deferred: [],
    excluded: [],
    missables: { overdue: [], pendingInRegion: [] },
    morality: { currentMorality: null, checkpoints: [], next: null },
    loadout: [],
    ...over,
  }
}

/** 沒填過的屬性：後端回 `Unknown`，跟「填了但不夠」是兩回事。 */
const unfilled: RequirementCheck = {
  requirement: { stat: '輕功', operator: 'AtLeast', value: 80 },
  status: 'Unknown',
  actual: null,
  gap: 0,
  message: '需要 輕功≥80，但尚未填寫「輕功」',
}

const aVocabulary = (over: Partial<Vocabulary> = {}): Vocabulary => ({
  routes: [],
  origins: [],
  ...over,
})

const fetchMock = vi.fn()

/**
 * 四支端點：計畫是 POST 且只回 id，事件與配裝的內容各一支可快取的 GET，詞彙表一支。
 * 測試給的是接好的計畫，`splitPlan` 幫忙拆成線上真正跑的形狀。
 */
function serve(plan: PlanResponse = aPlan(), vocabulary: Vocabulary = aVocabulary()): void {
  const { wire, events, loadout } = splitPlan(plan)

  fetchMock.mockImplementation((url: unknown, init?: { method?: string }) => {
    const body =
      init?.method === 'POST' ? wire
      : String(url).includes('/api/events') ? events
      : String(url).includes('/api/loadout') ? loadout
      : vocabulary

    return Promise.resolve({ ok: true, json: async () => body })
  })
}

/** 讓下一次（且只有下一次）問計畫失敗。詞彙表照常回，免得測到的是別的東西。 */
function failNextPlan(status: number): void {
  const ok = fetchMock.getMockImplementation()!
  let failed = false

  fetchMock.mockImplementation((url: unknown, init?: { method?: string }) => {
    if (init?.method === 'POST' && !failed) {
      failed = true
      return Promise.resolve({ ok: false, status })
    }
    return ok(url, init)
  })
}

const planCalls = () => fetchMock.mock.calls.filter(([, init]) => init?.method === 'POST')

/** 最後一次送去 /api/plan 的內容。整個 store 的重點就是這包東西對不對。 */
function lastRequest(): PlayerStateRequest {
  const [, init] = planCalls().at(-1) ?? []
  return JSON.parse(init.body)
}

beforeEach(() => {
  localStorage.clear()
  setActivePinia(createPinia())
  fetchMock.mockReset()
  // 內容那包是 module-level 快取的，不清的話這個測試會拿到上一個測試的事件
  resetGuideData()
  serve()
  vi.stubGlobal('fetch', fetchMock)
})

afterEach(() => vi.unstubAllGlobals())

describe('進度存檔', () => {
  it('沒填過任何東西也問得出計畫', async () => {
    const store = useProgressStore()

    await store.load()

    expect(planCalls()).toHaveLength(1)
    expect(lastRequest()).toEqual({
      playthrough: 1,
      origin: null,
      routes: [],
      unlocks: [],
      stats: {},
      completedEventIds: [],
    })
  })

  it('勾一件事就自動重新規劃', async () => {
    const store = useProgressStore()
    await store.load()

    store.toggleCompleted(anEvent({ id: 'a01-05' }))
    await flushPromises()

    expect(lastRequest().completedEventIds).toEqual(['a01-05'])
  })

  it('再勾一次就取消', async () => {
    const store = useProgressStore()
    const event = anEvent({ id: 'a01-05' })

    store.toggleCompleted(event)
    expect(store.isCompleted('a01-05')).toBe(true)

    store.toggleCompleted(event)
    expect(store.isCompleted('a01-05')).toBe(false)
  })

  it('已完成清單自己記著標題，取消勾選不必再查一次事件', () => {
    const store = useProgressStore()

    store.toggleCompleted(anEvent({ id: 'a01-05', title: '破廟錢箱', order: 120 }))

    expect(store.completed).toEqual([{ id: 'a01-05', title: '破廟錢箱', order: 120 }])
  })

  it('已完成的照攻略順序倒著排，最近做的在最前面', () => {
    const store = useProgressStore()

    store.toggleCompleted(anEvent({ id: 'a01-01', order: 70 }))
    store.toggleCompleted(anEvent({ id: 'a01-09', order: 260 }))
    store.toggleCompleted(anEvent({ id: 'a01-04', order: 110 }))

    expect(store.completed.map((c) => c.id)).toEqual(['a01-09', 'a01-04', 'a01-01'])
  })

  it('沒填的屬性不會送出去——後端把「沒填」跟「是 0」分得很開', async () => {
    const store = useProgressStore()

    store.setStat('道德', 5)
    await store.load()

    expect(lastRequest().stats).toEqual({ 道德: 5 })
  })

  it('但真的填 0 就要送 0', async () => {
    const store = useProgressStore()

    store.setStat('輕功', 0)
    await store.load()

    expect(lastRequest().stats).toEqual({ 輕功: 0 })
  })

  it('把屬性清空等於沒填過', async () => {
    const store = useProgressStore()
    store.setStat('輕功', 30)

    store.setStat('輕功', undefined)
    await store.load()

    expect(lastRequest().stats).toEqual({})
  })

  it('路線可以選也可以退掉', async () => {
    const store = useProgressStore()

    store.toggleRoute('江湖線')
    store.toggleRoute('羽衣線')
    store.toggleRoute('江湖線')
    await store.load()

    expect(lastRequest().routes).toEqual(['羽衣線'])
  })

  it('關掉分頁再回來，進度還在', async () => {
    const first = useProgressStore()
    first.setPlaythrough(2)
    first.setOrigin('少室山孤兒')
    first.setStat('道德', 5)
    first.toggleRoute('江湖線')
    first.toggleCompleted(anEvent({ id: 'a01-05' }))
    await flushPromises()

    setActivePinia(createPinia())
    const reopened = useProgressStore()
    await reopened.load()

    expect(lastRequest()).toEqual({
      playthrough: 2,
      origin: '少室山孤兒',
      routes: ['江湖線'],
      unlocks: [],
      stats: { 道德: 5 },
      completedEventIds: ['a01-05'],
    })
  })

  it('存檔壞掉就當作新開一局，不要整頁掛掉', async () => {
    localStorage.setItem(SAVE_KEY, '{ 這不是 JSON')

    const store = useProgressStore()
    await store.load()

    expect(store.error).toBeUndefined()
    expect(lastRequest().completedEventIds).toEqual([])
  })

  it('存檔少了欄位也照樣開得起來', async () => {
    localStorage.setItem(SAVE_KEY, JSON.stringify({ playthrough: 3 }))

    const store = useProgressStore()
    await store.load()

    expect(lastRequest()).toEqual({
      playthrough: 3,
      origin: null,
      routes: [],
      unlocks: [],
      stats: {},
      completedEventIds: [],
    })
  })

  it('重來一局會把存檔清乾淨', async () => {
    const store = useProgressStore()
    store.setStat('道德', 5)
    store.toggleCompleted(anEvent())
    await flushPromises()

    store.reset()
    await flushPromises()

    expect(lastRequest()).toEqual({
      playthrough: 1,
      origin: null,
      routes: [],
      unlocks: [],
      stats: {},
      completedEventIds: [],
    })
  })

  it('連續改好幾個欄位只會打一次 API', async () => {
    const store = useProgressStore()
    await store.load()
    fetchMock.mockClear()

    store.setStat('道德', 5)
    store.setStat('輕功', 30)
    store.toggleRoute('江湖線')
    await flushPromises()

    expect(planCalls()).toHaveLength(1)
  })

  it('抓失敗會記下原因，改個欄位就會再試一次', async () => {
    failNextPlan(500)
    const store = useProgressStore()

    await store.load()
    expect(store.error).toContain('500')

    store.setStat('道德', 5)
    await flushPromises()

    expect(store.error).toBeUndefined()
    expect(store.plan).toBeDefined()
  })

  it('要填的屬性欄位是看攻略問了什麼，不是寫死的', async () => {
    serve(
      aPlan({
        upcoming: [
          {
            event: anEvent(),
            requirements: {
              checks: [
                {
                  requirement: { stat: '輕功', operator: 'AtLeast', value: 30 },
                  status: 'Unknown',
                  actual: null,
                  gap: 0,
                  message: '需要 輕功≥30，但尚未填寫「輕功」',
                },
              ],
              isMet: false,
              blocking: [],
            },
            placement: 'Todo',
          },
        ],
      }),
    )

    const store = useProgressStore()
    await store.load()

    expect(store.statFields).toContain('輕功')
  })

  it('等條件那一段問的屬性也要出現在表單上', async () => {
    // 不然玩家永遠填不了那個數字，「條件到了自己浮上來」就不會發生
    serve(
      aPlan({
        deferred: [
          {
            event: anEvent({ id: 'a01-20', title: '臺階上的箱子' }),
            requirements: {
              checks: [unfilled],
              isMet: false,
              // 後端的 blocking 是 checks 裡沒過的那幾筆，不是另一份清單
              blocking: [unfilled],
            },
            placement: 'WaitingOnRequirement',
          },
        ],
      }),
    )

    const store = useProgressStore()
    await store.load()

    expect(store.statFields).toContain('輕功')
  })

  it('道德永遠列在第一個——整條攻略都在管它', async () => {
    const store = useProgressStore()

    await store.load()

    expect(store.statFields[0]).toBe('道德')
  })

  it('路線與出身選項是後端的詞彙表給的，不寫死在前端', async () => {
    serve(aPlan(), aVocabulary({ routes: ['江湖線', '羽衣線'], origins: ['少室山孤兒'] }))

    const store = useProgressStore()
    await store.load()

    expect(store.knownRoutes).toEqual(['江湖線', '羽衣線'])
    expect(store.knownOrigins).toEqual(['少室山孤兒'])
  })

  it('那條路線的事件全做完了，選項也不會從表單上消失', async () => {
    // 舊版是照計畫裡的事件反推的，會在玩家最需要確認自己走哪條線的時候剛好不見
    serve(aPlan(), aVocabulary({ routes: ['江湖線'] }))

    const store = useProgressStore()
    await store.load()

    expect(store.knownRoutes).toEqual(['江湖線'])
  })

  it('詞彙表抓不到也不會擋住整頁，存檔裡勾過的照樣列得出來', async () => {
    // 只有詞彙表掛掉：事件內容那包掛掉是另一回事，那時候計畫本來就畫不出來，該報錯
    const ok = fetchMock.getMockImplementation()!
    fetchMock.mockImplementation((url: unknown, init?: { method?: string }) =>
      String(url).includes('/api/vocabulary')
        ? Promise.resolve({ ok: false, status: 500 })
        : ok(url, init),
    )

    const store = useProgressStore()
    store.toggleRoute('江湖線')
    store.setOrigin('少室山孤兒')
    await store.load()

    expect(store.error).toBeUndefined()
    expect(store.knownRoutes).toEqual(['江湖線'])
    expect(store.knownOrigins).toEqual(['少室山孤兒'])
  })

  it('存檔裡勾過但詞彙表沒有的路線還是列得出來', async () => {
    // 詞彙表改名或拿掉某條路線時，玩家不該連自己勾過什麼都看不到
    serve(aPlan(), aVocabulary({ routes: ['江湖線'] }))

    const store = useProgressStore()
    store.toggleRoute('羽衣線')
    await store.load()

    expect(store.knownRoutes).toEqual(['江湖線', '羽衣線'])
  })

  it('查得到事件標題，選項才講得出鎖掉的是哪一件事', async () => {
    serve(
      aPlan({
        upcoming: [
          {
            event: anEvent({ id: 'a05-55', title: '找鄧連城進密道' }),
            requirements: { checks: [], isMet: true, blocking: [] },
            placement: 'Todo',
          },
        ],
      }),
    )

    const store = useProgressStore()
    store.toggleCompleted(anEvent({ id: 'a02-31', title: '逛窯子拿成都行酒令與素書' }))
    await store.load()

    expect(store.eventTitles['a05-55']).toBe('找鄧連城進密道')
    expect(store.eventTitles['a02-31']).toBe('逛窯子拿成都行酒令與素書')
  })

  it('填過的屬性不會因為那件事做完了就從表單消失', async () => {
    const store = useProgressStore()
    store.setStat('奇門', 12)

    await store.load()

    expect(store.statFields).toContain('奇門')
  })

  it('分歧選項從資料反推：只有兩個以上選項的事件才算', async () => {
    serve(
      aPlan({
        upcoming: [
          {
            event: anEvent({
              id: 'a11-37',
              choices: [aChoice({ unlocks: ['木晚風告白'] }), aChoice({ text: '選俠義' })],
            }),
            requirements: { checks: [], isMet: true, blocking: [] },
            placement: 'Todo',
          },
          {
            // 只有一個選項＝沒得分歧，那是「事件的結果」不是「你走的路」
            event: anEvent({
              id: 'a15-03',
              choices: [aChoice({ unlocks: ['加入全真教'] })],
            }),
            requirements: { checks: [], isMet: true, blocking: [] },
            placement: 'Todo',
          },
        ],
      }),
    )

    const store = useProgressStore()
    await store.load()

    expect(store.knownUnlocks).toEqual(['木晚風告白'])
  })

  it('勾過的分歧會送進請求，也不會因為那件事做完就從表單消失', async () => {
    const store = useProgressStore()
    await store.load()

    store.toggleUnlock('木晚風告白')
    await flushPromises()

    expect(lastRequest().unlocks).toEqual(['木晚風告白'])
    expect(store.knownUnlocks).toEqual(['木晚風告白'])

    store.toggleUnlock('木晚風告白')
    await flushPromises()

    expect(lastRequest().unlocks).toEqual([])
  })
})
