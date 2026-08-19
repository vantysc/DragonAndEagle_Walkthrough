import { flushPromises, mount } from '@vue/test-utils'
import { createPinia } from 'pinia'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { createMemoryHistory, createRouter } from 'vue-router'
import type {
  GuideChoice,
  GuideEvent,
  LoadoutAdvice,
  LoadoutItem,
  PlanResponse,
  PlannedEvent,
  Vocabulary,
} from '@/api/plan'
import { resetGuideData } from '@/lib/guideData'
import { splitPlan } from '@/lib/planFixture'
import { routes } from '@/router'
import { SAVE_KEY } from '@/stores/progress'
import PlanView from './PlanView.vue'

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
    text: '選項',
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

const planned = (event: GuideEvent, placement: PlannedEvent['placement'] = 'Todo'): PlannedEvent => ({
  event,
  requirements: { checks: [], isMet: true, blocking: [] },
  placement,
})

function anItem(over: Partial<LoadoutItem> = {}): LoadoutItem {
  return {
    id: '緞面狐皮襖',
    category: '裝備',
    fromEvent: 'a01-01',
    trait: null,
    requires: [],
    routes: [],
    advice: '趁道德還在 5 以下穿上。',
    endgame: false,
    ...over,
  }
}

const advises = (over: Partial<LoadoutAdvice> = {}): LoadoutAdvice => ({
  item: anItem(),
  source: anEvent(),
  requirements: { checks: [], isMet: true, blocking: [] },
  obtained: false,
  ...over,
})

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

const fetchMock = vi.fn()

/**
 * 計畫是 POST 且只回 id；事件與配裝的內容是另外兩支可快取的 GET。
 * 測試照樣給一份接好的計畫，這裡幫忙拆成線上真正跑的形狀。
 */
function respondWith(plan: PlanResponse, vocabulary: Vocabulary = { routes: [], origins: [] }) {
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

const lastPlanRequest = () => {
  const [, init] = fetchMock.mock.calls.filter(([, i]) => i?.method === 'POST').at(-1)!
  return JSON.parse(init.body)
}

async function render() {
  const router = createRouter({ history: createMemoryHistory(), routes })
  await router.push('/plan')
  await router.isReady()

  const wrapper = mount(PlanView, { global: { plugins: [router, createPinia()] } })
  await flushPromises()

  return wrapper
}

type Rendered = Awaited<ReturnType<typeof render>>

/** 依標題找一段。收起來的段落裡面是空的，要先點開才畫得出卡片。 */
function section(wrapper: Rendered, title: string) {
  const found = wrapper.findAll('.section').find((s) => s.get('.section-title').text() === title)

  if (!found) throw new Error(`找不到「${title}」這一段`)
  return found
}

beforeEach(() => {
  localStorage.clear()
  fetchMock.mockReset()
  // 內容那包是 module-level 快取的，不清的話這個測試會拿到上一個測試的事件
  resetGuideData()
  respondWith(aPlan())
  vi.stubGlobal('fetch', fetchMock)
})

afterEach(() => vi.unstubAllGlobals())

describe('進度追蹤頁', () => {
  it('把接下來該做的事列出來，附上原文出處', async () => {
    respondWith(aPlan({ upcoming: [planned(anEvent({ title: '破廟拿錢箱', article: 1 }))] }))

    const wrapper = await render()

    const card = wrapper.get('.event')
    expect(card.text()).toContain('破廟拿錢箱')
    expect(card.get('.event-source').attributes('href')).toBe('/articles/1')
  })

  it('勾一件事就送回後端重算', async () => {
    respondWith(aPlan({ upcoming: [planned(anEvent({ id: 'a01-05' }))] }))
    const wrapper = await render()

    await wrapper.get('.event-check').setValue(true)
    await flushPromises()

    expect(lastPlanRequest().completedEventIds).toEqual(['a01-05'])
  })

  it('會決定路線的選項要標出來，並提醒回存檔設定勾', async () => {
    // 後端不記玩家選了哪一個選項，所以這句提醒是路線過濾唯一接得上的方式
    respondWith(
      aPlan({
        upcoming: [
          planned(
            anEvent({
              title: '酒店門口存檔：江湖線／羽衣線分歧',
              choices: [aChoice({ text: '江湖線', route: '江湖線' }), aChoice({ text: '羽衣線' })],
            }),
          ),
        ],
      }),
    )

    const wrapper = await render()

    const card = wrapper.get('.event')
    expect(card.get('.tag-route').text()).toContain('江湖線')
    expect(card.get('.choice-route').text()).toContain('存檔設定')
  })

  it('選項鎖掉的事件顯示標題，不是丟一個事件 id 給人看', async () => {
    respondWith(
      aPlan({
        upcoming: [
          planned(
            anEvent({
              id: 'a05-52',
              title: '這裡選俠義會被劇情殺',
              choices: [aChoice({ text: '3 勒索', locksEvents: ['a05-55'] })],
            }),
          ),
          planned(anEvent({ id: 'a05-55', title: '找鄧連城進密道' })),
        ],
      }),
    )

    const wrapper = await render()

    expect(wrapper.get('.event').text()).toContain('找鄧連城進密道')
  })

  it('路線選項是後端的詞彙表給的，攻略還沒走到也選得起來', async () => {
    respondWith(aPlan(), { routes: ['江湖線', '羽衣線'], origins: [] })

    const wrapper = await render()

    expect(wrapper.text()).toContain('江湖線')
    expect(wrapper.text()).toContain('羽衣線')
  })

  it('條件沒到就照後端的話講清楚差多少', async () => {
    respondWith(
      aPlan({
        upcoming: [
          {
            event: anEvent(),
            requirements: {
              checks: [
                {
                  requirement: { stat: '輕功', operator: 'AtLeast', value: 30 },
                  status: 'Unmet',
                  actual: 12,
                  gap: 18,
                  message: '需要 輕功≥30，目前 12（差 18）',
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

    const wrapper = await render()

    expect(wrapper.get('.check-Unmet').text()).toBe('需要 輕功≥30，目前 12（差 18）')
  })

  it('錯過型事件會標出來，還會提醒離開這個地區前清掉', async () => {
    const missed = anEvent({ id: 'a01-09', title: '挖白無常的墓', missable: true, order: 260 })
    respondWith(
      aPlan({
        position: { order: 300, region: '荊襄' },
        missables: { overdue: [missed], pendingInRegion: [] },
      }),
    )

    const wrapper = await render()

    const warning = wrapper.get('.panel-danger')
    expect(warning.text()).toContain('已經走過頭')
    expect(warning.text()).toContain('挖白無常的墓')
    expect(warning.get('.tag-danger').text()).toBe('錯過就沒了')
  })

  it('沒有錯過風險時就不要放紅框嚇人', async () => {
    const wrapper = await render()

    expect(wrapper.find('.panel-danger').exists()).toBe(false)
  })

  it('道德偏離時直接顯示攻略的補救方法', async () => {
    const next = {
      checkpoint: {
        id: 'm01-收鬼手',
        label: '江夏雞窩收鬼手前',
        order: 300,
        target: '道德≤5',
        reason: null,
        remedyWhenTooHigh: '金兵大營選「圖利」-1。',
        remedyWhenTooLow: null,
        variants: [],
      },
      status: 'Unmet' as const,
      actual: 8,
      gap: 3,
      direction: 'NeedsLower' as const,
      advice: '道德 8，江夏雞窩收鬼手前需要 道德≤5，要降 3 點：金兵大營選「圖利」-1。',
    }

    respondWith(aPlan({ morality: { currentMorality: 8, checkpoints: [next], next } }))

    const wrapper = await render()

    expect(wrapper.text()).toContain('要降 3 點：金兵大營選「圖利」-1。')
  })

  it('本周目拿不到的東西要列原因，不能靜靜濾掉', async () => {
    respondWith(
      aPlan({
        excluded: [
          {
            event: anEvent({ title: '二周目限定的寶箱' }),
            reason: 'NewGamePlusOnly',
            message: '需要二周目以上，本周目拿不到',
          },
        ],
      }),
    )

    const wrapper = await render()

    expect(wrapper.text()).toContain('要二周目以上')
    expect(wrapper.text()).toContain('二周目限定的寶箱')
  })

  it('待辦依地區分段，只展開你人在的那一段', async () => {
    // 舊版是「再顯示 12 件」一直點。一次只該看到眼前這一段路。
    respondWith(
      aPlan({
        position: { order: 100, region: '荊襄' },
        upcoming: [
          planned(anEvent({ id: 'a01-01', title: '襄陽的事', region: '荊襄', order: 100 })),
          planned(anEvent({ id: 'a02-01', title: '江東的事', region: '江東', order: 900 })),
        ],
      }),
    )

    const wrapper = await render()

    expect(wrapper.text()).toContain('江東')
    expect(wrapper.findAll('.event')).toHaveLength(1)
    expect(wrapper.get('.event').text()).toContain('襄陽的事')
  })

  it('收起來的地區點開才把卡片畫出來', async () => {
    respondWith(
      aPlan({
        position: { order: 100, region: '荊襄' },
        upcoming: [
          planned(anEvent({ id: 'a01-01', region: '荊襄', order: 100 })),
          planned(anEvent({ id: 'a02-01', title: '江東的事', region: '江東', order: 900 })),
        ],
      }),
    )

    const wrapper = await render()
    await section(wrapper, '江東').get('.section-head').trigger('click')

    expect(wrapper.findAll('.event')).toHaveLength(2)
  })

  it('同一個地區走兩趟就是兩段，不會合併打亂順序', async () => {
    // 攻略在荊襄與江東之間來回七趟。合併同名地區等於把先後順序丟掉。
    respondWith(
      aPlan({
        position: { order: 100, region: '荊襄' },
        upcoming: [
          planned(anEvent({ id: 'a01-01', region: '荊襄', order: 100 })),
          planned(anEvent({ id: 'a02-01', region: '江東', order: 200 })),
          planned(anEvent({ id: 'a03-01', region: '荊襄', order: 300, article: 3 })),
        ],
      }),
    )

    const wrapper = await render()

    const titles = wrapper.findAll('.section-title').map((s) => s.text())
    expect(titles).toEqual(['荊襄', '江東', '荊襄'])
  })

  it('同一段路裡照地點再分小節', async () => {
    respondWith(
      aPlan({
        upcoming: [
          planned(anEvent({ id: 'a01-01', location: '破廟', order: 10 })),
          planned(anEvent({ id: 'a01-02', location: '襄陽城', order: 20 })),
        ],
      }),
    )

    const wrapper = await render()

    expect(wrapper.findAll('.stop-name').map((s) => s.text())).toEqual(['破廟', '襄陽城'])
  })

  it('瑣事不佔待辦的位置，要看得自己展開', async () => {
    respondWith(
      aPlan({
        upcoming: [
          planned(anEvent({ id: 'a01-01', title: '房子後面拔青鋒絕影劍' })),
          planned(anEvent({ id: 'a01-02', title: '往左撿垃圾', kind: '瑣事' })),
        ],
      }),
    )

    const wrapper = await render()
    expect(wrapper.findAll('.event')).toHaveLength(1)

    await section(wrapper, '順手的雜事').get('.section-head').trigger('click')
    expect(wrapper.text()).toContain('往左撿垃圾')
  })

  it('開局設定勾過任何一件事之後就收起來', async () => {
    const opening = planned(anEvent({ id: 'a00-01', title: '把速度調成兩倍', kind: '開局' }))
    respondWith(aPlan({ upcoming: [opening] }))

    const fresh = await render()
    expect(fresh.text()).toContain('把速度調成兩倍')

    // 勾了東西就代表早就過了建角色那一段，不必每次進來都再看一次
    localStorage.setItem(
      SAVE_KEY,
      JSON.stringify({ completed: [{ id: 'a01-01', title: '進城', order: 70 }] }),
    )
    const later = await render()

    expect(later.text()).not.toContain('把速度調成兩倍')
  })

  it('錯過型事件就算標成瑣事也還是留在待辦', async () => {
    // missable 蓋過分級。這是全站最重要的旗標，不能被一句「這是瑣事」吃掉。
    respondWith(
      aPlan({
        upcoming: [
          planned(anEvent({ id: 'a01-09', title: '挖白無常的墓', kind: '瑣事', missable: true })),
        ],
      }),
    )

    const wrapper = await render()

    expect(wrapper.get('.event').text()).toContain('挖白無常的墓')
  })

  it('重大抉擇要在一排標籤裡看得出來', async () => {
    respondWith(aPlan({ upcoming: [planned(anEvent({ kind: '決策' }))] }))

    const wrapper = await render()

    expect(wrapper.get('.tag-kind').text()).toBe('重大抉擇')
  })

  it('等條件的事件另外放，並說得出還差什麼', async () => {
    const blocked = {
      requirement: { stat: '輕功', operator: 'AtLeast' as const, value: 80 },
      status: 'Unmet' as const,
      actual: 12,
      gap: 68,
      message: '需要 輕功≥80，目前 12（差 68）',
    }

    respondWith(
      aPlan({
        deferred: [
          {
            event: anEvent({ id: 'a01-20', title: '臺階上的箱子' }),
            requirements: { checks: [blocked], isMet: false, blocking: [blocked] },
            placement: 'WaitingOnRequirement',
          },
        ],
      }),
    )

    const wrapper = await render()
    expect(wrapper.findAll('.event')).toHaveLength(0)

    await section(wrapper, '等條件到了').get('.section-head').trigger('click')
    expect(wrapper.text()).toContain('臺階上的箱子')
    expect(wrapper.get('.check-Unmet').text()).toContain('差 68')
  })

  it('條件到了就標「可以回頭做了」，不必自己記', async () => {
    // 「我不可能記的住」的正解：讓站記，不要讓人記。回訪事件照定義都在你身後，
    // 所以它不能被「只往前看」那條篩選吃掉，那一段也不能是收起來的。
    respondWith(
      aPlan({
        position: { order: 500, region: '荊襄' },
        upcoming: [planned(anEvent({ id: 'a01-20', title: '臺階上的箱子' }), 'Revisit')],
      }),
    )

    const wrapper = await render()

    expect(wrapper.get('.event').text()).toContain('條件到了，可以回頭做了')
    expect(wrapper.find('.skipped-toggle').exists()).toBe(false)
  })

  it('先記著的那幾件不混進待辦', async () => {
    respondWith(
      aPlan({
        deferred: [planned(anEvent({ id: 'a01-33', title: '記住賭場位置', kind: '回訪' }), 'Remember')],
      }),
    )

    const wrapper = await render()
    expect(wrapper.findAll('.event')).toHaveLength(0)

    await section(wrapper, '先記著').get('.section-head').trigger('click')
    expect(wrapper.text()).toContain('記住賭場位置')
  })

  it('配裝面板說得出現在該穿什麼、出自哪一篇', async () => {
    respondWith(
      aPlan({
        loadout: [
          advises({
            item: anItem({ id: '細斟北斗劍法', category: '武功', trait: '七星劍意：劍法傷害+10' }),
            source: anEvent({ title: '破廟拿錢箱', article: 5 }),
          }),
        ],
      }),
    )

    const wrapper = await render()

    const kit = wrapper.get('.kit')
    expect(kit.text()).toContain('細斟北斗劍法')
    expect(kit.text()).toContain('七星劍意')
    expect(kit.get('a').attributes('href')).toBe('/articles/5')
  })

  it('拿到了卻穿不上要講清楚是哪一條卡住', async () => {
    // 東西已經在背包裡最容易被當成沒事，等道德升上去才發現窗口關了
    const blocked = {
      requirement: { stat: '道德', operator: 'AtMost' as const, value: 5 },
      status: 'Unmet' as const,
      actual: 8,
      gap: 3,
      message: '需要 道德≤5，目前 8（超出 3）',
    }

    respondWith(
      aPlan({
        loadout: [
          advises({
            obtained: true,
            requirements: { checks: [blocked], isMet: false, blocking: [blocked] },
          }),
        ],
      }),
    )

    const wrapper = await render()

    expect(wrapper.get('.kit .tag-danger').text()).toBe('拿到了，還不能用')
    expect(wrapper.get('.kit .check-Unmet').text()).toContain('超出 3')
  })

  it('已經到手又用得上的只留一行名字，不佔位置', async () => {
    respondWith(aPlan({ loadout: [advises({ obtained: true })] }))

    const wrapper = await render()

    expect(wrapper.findAll('.kit')).toHaveLength(0)
    expect(wrapper.get('.kit-settled').text()).toContain('緞面狐皮襖')
  })

  it('待辦預設只往前看，落在身後的另外算', async () => {
    respondWith(
      aPlan({
        position: { order: 500, region: '荊襄' },
        upcoming: [
          planned(anEvent({ id: 'a01-01', title: '身後沒勾的', order: 70 })),
          planned(anEvent({ id: 'a02-01', title: '接下來要做的', order: 600 })),
        ],
      }),
    )

    const wrapper = await render()
    expect(wrapper.findAll('.event')).toHaveLength(1)
    expect(wrapper.get('.event').text()).toContain('接下來要做的')

    await wrapper.get('.skipped-toggle input').setValue(true)
    expect(wrapper.findAll('.event')).toHaveLength(2)
  })

  it('屬性欄位留白不會被當成 0 送出去', async () => {
    const wrapper = await render()
    fetchMock.mockClear()

    const morality = wrapper.get('.stats input')
    await morality.setValue('5')
    await morality.setValue('')
    await flushPromises()

    const [, init] = fetchMock.mock.calls.at(-1)!
    expect(JSON.parse(init.body).stats).toEqual({})
  })

  it('要填哪些屬性是看攻略問了什麼', async () => {
    respondWith(
      aPlan({
        upcoming: [
          {
            event: anEvent(),
            requirements: {
              checks: [
                {
                  requirement: { stat: '奇門', operator: 'AtLeast', value: 20 },
                  status: 'Unknown',
                  actual: null,
                  gap: 0,
                  message: '需要 奇門≥20，但尚未填寫「奇門」',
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

    const wrapper = await render()

    expect(wrapper.get('.stats').text()).toContain('奇門')
  })

  it('算不出計畫就說算不出來，不要留白畫面', async () => {
    fetchMock.mockResolvedValue({ ok: false, status: 500 })

    const wrapper = await render()

    expect(wrapper.get('.status-error').text()).toContain('500')
    expect(wrapper.findAll('.event')).toHaveLength(0)
  })
})
