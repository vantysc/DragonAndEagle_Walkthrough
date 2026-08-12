import { flushPromises, mount } from '@vue/test-utils'
import { createPinia } from 'pinia'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { createMemoryHistory, createRouter } from 'vue-router'
import type { GuideChoice, GuideEvent, PlanResponse, PlannedEvent, Vocabulary } from '@/api/plan'
import { routes } from '@/router'
import PlanView from './PlanView.vue'

function anEvent(over: Partial<GuideEvent> = {}): GuideEvent {
  return {
    id: 'a01-01',
    article: 1,
    region: '荊襄',
    location: '襄陽城',
    title: '進城遇官兵',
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

const planned = (event: GuideEvent): PlannedEvent => ({
  event,
  requirements: { checks: [], isMet: true, blocking: [] },
})

function aPlan(over: Partial<PlanResponse> = {}): PlanResponse {
  return {
    position: { order: 0, region: '' },
    upcoming: [],
    excluded: [],
    missables: { overdue: [], pendingInRegion: [] },
    morality: { currentMorality: null, checkpoints: [], next: null },
    ...over,
  }
}

const fetchMock = vi.fn()

/** 計畫是 POST，詞彙表是 GET。 */
function respondWith(plan: PlanResponse, vocabulary: Vocabulary = { routes: [], origins: [] }) {
  fetchMock.mockImplementation((_url: unknown, init?: { method?: string }) =>
    Promise.resolve({
      ok: true,
      json: async () => (init?.method === 'POST' ? plan : vocabulary),
    }),
  )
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

beforeEach(() => {
  localStorage.clear()
  fetchMock.mockReset()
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

  it('待辦太長就先給一頁，不要一次倒 296 件出來', async () => {
    respondWith(
      aPlan({
        upcoming: Array.from({ length: 30 }, (_, i) =>
          planned(anEvent({ id: `a01-${i}`, order: i * 10 })),
        ),
      }),
    )

    const wrapper = await render()
    expect(wrapper.findAll('.event')).toHaveLength(12)

    await wrapper.get('.more-button').trigger('click')
    expect(wrapper.findAll('.event')).toHaveLength(24)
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
