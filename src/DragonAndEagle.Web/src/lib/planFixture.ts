import type {
  GuideEvent,
  LoadoutEntry,
  PlanResponse,
  PlanResponseWire,
} from '@/api/plan'

/**
 * 測試用：把一份「接好內容」的計畫拆回線上真正跑的三包。
 *
 * 測試照樣寫成看得懂的完整形狀（哪一則事件排在哪一段），這裡再拆成 `/api/plan` 的
 * id 版加上 `/api/events`、`/api/loadout` 兩包內容。這樣測試斷言的是畫面行為，
 * 不必為了傳輸格式重寫一遍；而拆／接兩邊對不上時，整批測試會立刻紅。
 */
export function splitPlan(plan: PlanResponse): {
  wire: PlanResponseWire
  events: GuideEvent[]
  loadout: LoadoutEntry[]
} {
  const events = new Map<string, GuideEvent>()
  const remember = (e: GuideEvent) => {
    events.set(e.id, e)
    return e.id
  }

  const loadout = plan.loadout.map((a) => ({
    item: a.item,
    sourceTitle: a.source.title,
    sourceArticle: a.source.article,
  }))

  const wire: PlanResponseWire = {
    position: plan.position,
    upcoming: plan.upcoming.map((p) => ({
      eventId: remember(p.event),
      requirements: p.requirements,
      placement: p.placement,
    })),
    deferred: plan.deferred.map((p) => ({
      eventId: remember(p.event),
      requirements: p.requirements,
      placement: p.placement,
    })),
    excluded: plan.excluded.map((x) => ({
      eventId: remember(x.event),
      reason: x.reason,
      message: x.message,
    })),
    missables: {
      overdue: plan.missables.overdue.map(remember),
      pendingInRegion: plan.missables.pendingInRegion.map(remember),
    },
    morality: plan.morality,
    loadout: plan.loadout.map((a) => ({
      itemId: a.item.id,
      sourceEventId: remember(a.source),
      requirements: a.requirements,
      obtained: a.obtained,
    })),
  }

  return { wire, events: [...events.values()], loadout }
}
