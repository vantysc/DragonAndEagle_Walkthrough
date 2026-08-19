import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { GuideEvent, LoadoutEntry, PlanResponseWire } from '@/api/plan'
import { hydratePlan, loadGuideData, resetGuideData } from './guideData'

const anEvent = (over: Partial<GuideEvent> = {}): GuideEvent => ({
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
})

const anEntry = (id: string): LoadoutEntry => ({
  item: {
    id,
    category: '裝備',
    fromEvent: 'a01-01',
    trait: null,
    requires: [],
    routes: [],
    advice: '穿上。',
    endgame: false,
  },
  sourceTitle: '進城遇官兵',
  sourceArticle: 1,
})

const aWire = (over: Partial<PlanResponseWire> = {}): PlanResponseWire => ({
  position: { order: 0, region: '' },
  upcoming: [],
  deferred: [],
  excluded: [],
  missables: { overdue: [], pendingInRegion: [] },
  morality: { currentMorality: null, checkpoints: [], next: null },
  loadout: [],
  ...over,
})

const met = { checks: [], isMet: true, blocking: [] }

const fetchMock = vi.fn()

beforeEach(() => {
  resetGuideData()
  fetchMock.mockReset()
  fetchMock.mockImplementation((url: unknown) =>
    Promise.resolve({
      ok: true,
      json: async () =>
        String(url).includes('/api/events') ? [anEvent()] : [anEntry('緞面狐皮襖')],
    }),
  )
  vi.stubGlobal('fetch', fetchMock)
})

afterEach(() => vi.unstubAllGlobals())

describe('攻略內容', () => {
  it('整包只抓一次：之後每次改進度都只重問計畫', async () => {
    await Promise.all([loadGuideData(), loadGuideData()])
    await loadGuideData()

    expect(fetchMock).toHaveBeenCalledTimes(2)
  })

  it('抓失敗不會把失敗記在快取裡，下一次還會再試', async () => {
    fetchMock.mockImplementation(() => Promise.resolve({ ok: false, status: 500 }))
    await expect(loadGuideData()).rejects.toThrow()

    fetchMock.mockImplementation((url: unknown) =>
      Promise.resolve({
        ok: true,
        json: async () =>
          String(url).includes('/api/events') ? [anEvent()] : [anEntry('緞面狐皮襖')],
      }),
    )

    const data = await loadGuideData()
    expect(data.events.get('a01-01')?.title).toBe('進城遇官兵')
  })

  it('計畫接回內容：五袋都從 id 換成整則事件', async () => {
    const data = await loadGuideData()

    const plan = hydratePlan(
      aWire({
        upcoming: [{ eventId: 'a01-01', requirements: met, placement: 'Todo' }],
        missables: { overdue: ['a01-01'], pendingInRegion: [] },
        loadout: [
          {
            itemId: '緞面狐皮襖',
            sourceEventId: 'a01-01',
            requirements: met,
            obtained: false,
          },
        ],
      }),
      data,
    )

    expect(plan.upcoming[0].event.title).toBe('進城遇官兵')
    expect(plan.missables.overdue[0].id).toBe('a01-01')
    expect(plan.loadout[0].item.id).toBe('緞面狐皮襖')
    expect(plan.loadout[0].source.article).toBe(1)
  })

  it('查不到的 id 就跳過，不要整頁白掉', async () => {
    // 部署到一半時前端可能拿的是舊的那包內容。少畫一張卡片，比整個 /plan 掛掉好。
    const data = await loadGuideData()

    const plan = hydratePlan(
      aWire({
        upcoming: [
          { eventId: 'a99-99', requirements: met, placement: 'Todo' },
          { eventId: 'a01-01', requirements: met, placement: 'Todo' },
        ],
      }),
      data,
    )

    expect(plan.upcoming.map((p) => p.event.id)).toEqual(['a01-01'])
  })
})
