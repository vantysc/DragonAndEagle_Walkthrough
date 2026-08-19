import {
  fetchEvents,
  fetchLoadout,
  type GuideEvent,
  type LoadoutItem,
  type PlanResponse,
  type PlanResponseWire,
} from '@/api/plan'

/**
 * 攻略內容本身：事件與配裝項目，以 id 查得到。
 *
 * 這兩包不吃存檔、整個部署期間不變，所以只抓一次；後端給了 ETag，就算重新整理也只會
 * 換回一個 304。`/api/plan` 因此可以只回 id——它是 POST，每勾一件事就重來一次，
 * 內容留在裡面等於每次都重付一遍。
 */
export interface GuideData {
  events: Map<string, GuideEvent>
  loadout: Map<string, LoadoutItem>
}

let cached: Promise<GuideData> | undefined

/** 整個 app 只會真的抓一次。多個元件同時要也共用同一個 promise。 */
export function loadGuideData(): Promise<GuideData> {
  cached ??= Promise.all([fetchEvents(), fetchLoadout()])
    .then(([events, loadout]) => ({
      events: new Map(events.map((e) => [e.id, e])),
      loadout: new Map(loadout.map((entry) => [entry.item.id, entry.item])),
    }))
    .catch((e: unknown) => {
      // 失敗的 promise 不要留著，不然一次網路不順就整個 session 都拿不到內容了
      cached = undefined
      throw e
    })

  return cached
}

/** 只給測試用：清掉 module-level 的快取。 */
export function resetGuideData(): void {
  cached = undefined
}

/**
 * 把只有 id 的計畫接回內容。
 *
 * 查不到的 id 就跳過而不是丟例外：後端的驗證器保證兩邊對得上，但萬一部署到一半、
 * 前端拿的是舊的那包內容，少畫一張卡片也比整頁白掉好。
 */
export function hydratePlan(wire: PlanResponseWire, data: GuideData): PlanResponse {
  const events = (ids: string[]) =>
    ids.map((id) => data.events.get(id)).filter((e) => e !== undefined)

  return {
    position: wire.position,
    upcoming: hydratePlanned(wire.upcoming, data),
    deferred: hydratePlanned(wire.deferred, data),
    excluded: wire.excluded.flatMap((x) => {
      const event = data.events.get(x.eventId)
      return event ? [{ event, reason: x.reason, message: x.message }] : []
    }),
    missables: {
      overdue: events(wire.missables.overdue),
      pendingInRegion: events(wire.missables.pendingInRegion),
    },
    morality: wire.morality,
    loadout: wire.loadout.flatMap((a) => {
      const item = data.loadout.get(a.itemId)
      const source = data.events.get(a.sourceEventId)
      return item && source
        ? [{ item, source, requirements: a.requirements, obtained: a.obtained }]
        : []
    }),
  }
}

function hydratePlanned(
  refs: PlanResponseWire['upcoming'],
  data: GuideData,
): PlanResponse['upcoming'] {
  return refs.flatMap((p) => {
    const event = data.events.get(p.eventId)
    return event ? [{ event, requirements: p.requirements, placement: p.placement }] : []
  })
}
