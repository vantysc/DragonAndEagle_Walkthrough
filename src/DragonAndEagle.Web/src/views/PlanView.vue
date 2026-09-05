<script setup lang="ts">
import { computed, onMounted, reactive, ref } from 'vue'
import { RouterLink } from 'vue-router'
import type {
  EventKind,
  ExclusionReason,
  MoralityCheckpointStatus,
  PlannedEvent,
} from '@/api/plan'
import PlanEventCard from '@/components/PlanEventCard.vue'
import CollapsibleSection from '@/components/CollapsibleSection.vue'
import { useProgressStore } from '@/stores/progress'

const progress = useProgressStore()

onMounted(() => progress.load())

// 剛開始用的人先看到設定；已經在走的人不必每次都被那一坨表單擋著
const setupOpen = ref(progress.save.completed.length === 0)

const includeSkipped = ref(false)

/**
 * 哪些區塊展開著。
 *
 * 不是元件自己的狀態：預設值要看進度算（現在人在哪一段、開局勾完了沒），而重新規劃
 * 之後這份展開狀態要留著，不能每勾一件事就全部彈回去。
 */
const open = reactive<Record<string, boolean>>({})
const isOpen = (key: string, byDefault = false) => open[key] ?? byDefault
const toggle = (key: string, byDefault = false) => (open[key] = !isOpen(key, byDefault))

const position = computed(() => progress.plan?.position ?? { order: 0, region: '' })
const upcoming = computed(() => progress.plan?.upcoming ?? [])
const deferred = computed(() => progress.plan?.deferred ?? [])

/**
 * 待辦預設只往前看。位置之前沒勾的多半是真的略過了，該提醒的已經在錯過警告裡。
 *
 * `Revisit` 是唯一的例外，而且非例外不可：後端的定義就是「在你身後、條件現在夠了」，
 * 照順序篩會把它全部篩掉，等於這條規則從來沒生效過。
 */
const isRevisit = (p: PlannedEvent) => p.placement === 'Revisit'

const ahead = computed(() =>
  upcoming.value.filter((p) => p.event.order >= position.value.order || isRevisit(p)),
)
const skipped = computed(() =>
  upcoming.value.filter((p) => p.event.order < position.value.order && !isRevisit(p)),
)

const todo = computed(() => (includeSkipped.value ? upcoming.value : ahead.value))

/**
 * 這件事該不該從主清單收起來。
 *
 * `missable` 蓋過分級：錯過型事件不管標成什麼都留在主清單。它是全站最重要的旗標，
 * 不能被一句「這是瑣事」吃掉。
 */
const tucked = (p: PlannedEvent, kind: EventKind) => !p.event.missable && p.event.kind === kind

const chores = computed(() => todo.value.filter((p) => tucked(p, '瑣事')))
const openingSteps = computed(() => todo.value.filter((p) => tucked(p, '開局')))

/** 主清單：重大抉擇、拿得到東西的、動到道德悟性的，加上所有錯過型事件。 */
const worthShowing = computed(() =>
  todo.value.filter((p) => !tucked(p, '瑣事') && !tucked(p, '開局')),
)

interface Stop {
  location: string
  items: PlannedEvent[]
}

interface Leg {
  key: string
  region: string
  count: number
  /** 「第 1 篇」或「第 1–2 篇」，讓兩段同名的路分得出先後。 */
  articles: string
  lastOrder: number
  stops: Stop[]
}

/**
 * 把待辦切成一段一段的路。
 *
 * 不是把同名地區合併：攻略在荊襄與江東之間來回七趟，合起來會把先後順序打散，而順序
 * 正是這份資料唯一的價值。連續的同地區事件算一段，走回去就是新的一段；地點同理。
 */
const legs = computed<Leg[]>(() => {
  const built: Leg[] = []

  for (const p of worthShowing.value) {
    const { region, location, order, article } = p.event

    let leg = built.at(-1)

    if (leg?.region !== region) {
      leg = {
        key: `leg:${region}:${order}`,
        region,
        count: 0,
        articles: `第 ${article} 篇`,
        lastOrder: order,
        stops: [],
      }
      built.push(leg)
    }

    let stop = leg.stops.at(-1)

    if (stop?.location !== location) {
      stop = { location, items: [] }
      leg.stops.push(stop)
    }

    stop.items.push(p)
    leg.count++
    leg.lastOrder = order

    const first = leg.stops[0].items[0].event.article
    leg.articles = first === article ? `第 ${article} 篇` : `第 ${first}–${article} 篇`
  }

  return built
})

/** 人在哪一段。那一段預設展開，其他收起來——一次只該看到眼前這一段路。 */
const currentLeg = computed(
  () => legs.value.find((leg) => leg.lastOrder >= position.value.order)?.key,
)

/**
 * 這一段預不預設展開。
 *
 * 除了眼前這一段，撿回來的回訪事件那一段也要開著：它在你身後，收起來就跟沒撿回來
 * 一樣，而「不必自己記」正是它存在的理由。
 */
const opensByDefault = (leg: Leg) =>
  leg.key === currentLeg.value ||
  leg.stops.some((stop) => stop.items.some(isRevisit))

const loadout = computed(() => progress.plan?.loadout ?? [])

/**
 * 現在該處理的配裝。
 *
 * 「拿到了卻用不上」排最前面：那多半是道德窗口（緞面狐皮襖要道德 ≤5），窗口過了就
 * 補不回來，而東西已經在背包裡，最容易被當成沒事。
 */
const loadoutTodo = computed(() => [
  ...loadout.value.filter((a) => a.obtained && !a.requirements.isMet),
  ...loadout.value.filter((a) => !a.obtained),
])

/** 到手而且用得上的。只留一行名字，證明它有在算，不佔位置。 */
const settledKit = computed(() =>
  loadout.value.filter((a) => a.obtained && a.requirements.isMet).map((a) => a.item.id),
)

const done = computed(() => progress.completed.length)
const total = computed(() => done.value + upcoming.value.length + deferred.value.length)

const waiting = computed(() => deferred.value.filter((p) => p.placement === 'WaitingOnRequirement'))
const remembered = computed(() => deferred.value.filter((p) => p.placement === 'Remember'))

const missables = computed(
  () => progress.plan?.missables ?? { overdue: [], pendingInRegion: [] },
)
const hasMissableWarning = computed(
  () => missables.value.overdue.length > 0 || missables.value.pendingInRegion.length > 0,
)

const excludedByReason = computed(() => {
  const groups = new Map<ExclusionReason, { message: string; titles: string[] }>()

  for (const item of progress.plan?.excluded ?? []) {
    const group = groups.get(item.reason) ?? { message: item.message, titles: [] }
    group.titles.push(item.event.title)
    groups.set(item.reason, group)
  }

  return [...groups]
})

const reasonLabels: Record<ExclusionReason, string> = {
  NewGamePlusOnly: '要二周目以上',
  OriginMismatch: '限定別的出身',
  RouteMismatch: '屬於你沒走的路線',
}

const moralityClass = (status: MoralityCheckpointStatus) => `check-${status.status}`

const statValue = (name: string) => progress.save.stats[name] ?? ''

function onStatInput(name: string, raw: string): void {
  const value = Number(raw.trim())

  // 空字串是「沒填」，跟填 0 不一樣：Number('') 是 0，所以要先擋掉
  progress.setStat(name, raw.trim() === '' || !Number.isFinite(value) ? undefined : value)
}

function onReset(): void {
  if (confirm('把周目、屬性與所有勾好的進度都清掉，重新開始？')) progress.reset()
}
</script>

<template>
  <section>
    <header class="page-head">
      <h1>進度追蹤</h1>
      <p class="lede">
        勾掉做完的事，這裡就會照你目前的道德與屬性算出接下來該做什麼、哪些再不做就沒了。
        進度只存在這台電腦的瀏覽器裡。
      </p>
    </header>

    <p v-if="progress.saveError" class="status status-error">
      進度存不進瀏覽器，關掉分頁就會不見：{{ progress.saveError }}
    </p>

    <!-- 桌機分兩欄：左邊是設定與道德（釘著不動），右邊是眼前該做的事；
         四格總覽橫跨兩欄擺在最上面，它講的是整局，不屬於任何一欄 -->
    <div class="plan-grid">
    <dl v-if="progress.plan" class="scoreboard">
      <div>
        <dt>已完成</dt>
        <dd>{{ done }} / {{ total }}</dd>
      </div>
      <div>
        <dt>目前位置</dt>
        <dd>{{ position.region || '還沒開始' }}</dd>
      </div>
      <div>
        <dt>道德</dt>
        <!-- 四格裡只有這一格是會被檢查點卡住的數字，用霞光的金色挑出來 -->
        <dd class="score-morality">{{ progress.plan.morality.currentMorality ?? '未填' }}</dd>
      </div>
      <div>
        <dt>下一個檢查點</dt>
        <dd class="score-line">
          {{ progress.plan.morality.next?.checkpoint.target ?? '走完了' }}
          <template v-if="progress.plan.morality.next">
            ・{{ progress.plan.morality.next.checkpoint.label }}
          </template>
        </dd>
      </div>
    </dl>

    <div class="plan-side">
    <details class="panel" :open="setupOpen">
      <summary class="panel-title"><h2>存檔設定</h2></summary>

      <div class="field">
        <label for="playthrough">第幾周目</label>
        <input
          id="playthrough"
          type="number"
          min="1"
          :value="progress.save.playthrough"
          @input="progress.setPlaythrough(Number(($event.target as HTMLInputElement).value))"
        />
        <p class="hint">一周目會把「要二周目以上」的東西標開，不會塞進待辦。</p>
      </div>

      <div class="field">
        <label for="origin">出身</label>
        <select
          id="origin"
          :value="progress.save.origin ?? ''"
          @change="progress.setOrigin(($event.target as HTMLSelectElement).value || null)"
        >
          <option value="">未選（不篩掉任何出身限定的內容）</option>
          <option v-for="origin in progress.knownOrigins" :key="origin" :value="origin">
            {{ origin }}
          </option>
        </select>
      </div>

      <!-- 預設攤開：路線是這張表最先要填的一格，收著會讓人以為沒得選 -->
      <details v-if="progress.knownRoutes.length" class="field field-fold" open>
        <summary>
          已選路線
          <span v-if="progress.save.routes.length" class="fold-count">
            已選 {{ progress.save.routes.length }}
          </span>
        </summary>
        <!-- 膠囊要包一層：直接掛在 .field 底下會被 .field > label 的 display:block 撐成整行 -->
        <div class="chip-row">
          <label v-for="route in progress.knownRoutes" :key="route" class="choice-chip">
            <input
              type="checkbox"
              :checked="progress.save.routes.includes(route)"
              @change="progress.toggleRoute(route)"
            />
            {{ route }}
          </label>
        </div>
        <p class="hint">都不選就兩邊都列出來——分岔多半在中期，還沒選定前不該先藏掉。</p>
      </details>

      <!--
        分歧有幾十個，攤開來側欄會比右邊整排事件還長。收起來只佔一行，勾過幾個掛在標題右邊
        ——收著也知道自己選了什麼，不用展開確認。
      -->
      <details v-if="progress.knownUnlocks.length" class="field field-fold">
        <summary>
          你走的分歧
          <span v-if="progress.save.unlocks.length" class="fold-count">
            已選 {{ progress.save.unlocks.length }}
          </span>
        </summary>
        <div class="chip-row">
          <label v-for="unlock in progress.knownUnlocks" :key="unlock" class="choice-chip">
            <input
              type="checkbox"
              :checked="progress.save.unlocks.includes(unlock)"
              @change="progress.toggleUnlock(unlock)"
            />
            {{ unlock }}
          </label>
        </div>
        <p class="hint">
          有些選擇要隔幾篇才看得出差別——勾了之後，受影響的道德檢查點會自己改成你這條線該對的數字。
        </p>
      </details>

      <div class="field">
        <span class="field-label">目前屬性</span>
        <div class="stats">
          <label v-for="stat in progress.statFields" :key="stat">
            <span>{{ stat }}</span>
            <!-- size="1" 把輸入框的固有寬度壓到最小；沒有它，CSS 的 min-width:0 只是
                 允許它被壓縮，兩欄仍會用 min-content 把 320px 的側欄撐爆 -->
            <input
              type="number"
              size="1"
              :value="statValue(stat)"
              placeholder="未填"
              @input="onStatInput(stat, ($event.target as HTMLInputElement).value)"
            />
          </label>
        </div>
        <p class="hint">
          留白是「還沒填」，跟填 0 不一樣：沒填的條件會顯示成無從判斷。填新這裡，
          等條件的事件與裝備就會自己跳回待辦。
        </p>
      </div>

      <button type="button" class="danger-button" @click="onReset">重來一局</button>
    </details>

    <section v-if="progress.plan" class="panel">
      <h2>道德</h2>

      <p v-if="progress.plan.morality.next" :class="moralityClass(progress.plan.morality.next)">
        下一個檢查點：{{ progress.plan.morality.next.advice }}
      </p>
      <p v-else class="hint">道德時間軸已經走完了。</p>

      <details>
        <summary>整條時間軸（{{ progress.plan.morality.checkpoints.length }} 個檢查點）</summary>
        <ol class="timeline">
          <li
            v-for="status in progress.plan.morality.checkpoints"
            :key="status.checkpoint.id"
            :class="moralityClass(status)"
          >
            <p class="timeline-head">
              <strong>{{ status.checkpoint.label }}</strong>
              <span class="tag">{{ status.checkpoint.target }}</span>
            </p>
            <p>{{ status.advice }}</p>
            <p v-if="status.checkpoint.reason" class="hint">{{ status.checkpoint.reason }}</p>
          </li>
        </ol>
      </details>
    </section>
    </div>

    <div class="plan-main">
    <p v-if="progress.error" class="status status-error">算不出計畫：{{ progress.error }}</p>

    <p v-else-if="!progress.plan" class="status">讀取中…</p>

    <template v-else>
      <section v-if="hasMissableWarning" class="panel panel-danger">
        <h2>錯過警告</h2>

        <template v-if="missables.overdue.length">
          <h3>已經走過頭（{{ missables.overdue.length }}）</h3>
          <p class="hint">攻略排在你目前位置之前，還沒勾。有些回頭還做得到，有些已經沒了。</p>
          <PlanEventCard
            v-for="event in missables.overdue"
            :key="event.id"
            :event="event"
            :titles="progress.eventTitles"
            :completed="progress.isCompleted(event.id)"
            @toggle="progress.toggleCompleted(event)"
          />
        </template>

        <template v-if="missables.pendingInRegion.length">
          <h3>離開{{ position.region }}前要清掉（{{ missables.pendingInRegion.length }}）</h3>
          <PlanEventCard
            v-for="event in missables.pendingInRegion"
            :key="event.id"
            :event="event"
            :titles="progress.eventTitles"
            :completed="progress.isCompleted(event.id)"
            @toggle="progress.toggleCompleted(event)"
          />
        </template>
      </section>

      <section v-if="loadout.length" class="panel kit-panel">
        <h2>現在該穿什麼、該學什麼</h2>
        <p class="hint">
          只列你已經走到的地方拿得到的東西。整份表在<RouterLink :to="{ name: 'loadout' }"
            >配裝表</RouterLink
          >。
        </p>

        <ul v-if="loadoutTodo.length" class="kit-list">
          <li v-for="advice in loadoutTodo" :key="advice.item.id" class="kit">
            <p class="kit-head">
              <span class="kit-name">{{ advice.item.id }}</span>
              <span class="tag">{{ advice.item.category }}</span>
              <span v-if="advice.obtained" class="tag tag-danger">拿到了，還不能用</span>
              <span v-else class="tag">還沒拿</span>
              <span v-for="route in advice.item.routes" :key="route" class="tag tag-route">
                {{ route }}
              </span>
            </p>

            <p v-if="advice.item.trait" class="kit-trait">{{ advice.item.trait }}</p>

            <ul v-if="advice.requirements.blocking.length" class="checks">
              <li
                v-for="check in advice.requirements.blocking"
                :key="check.requirement.stat"
                :class="`check-${check.status}`"
              >
                {{ check.message }}
              </li>
            </ul>

            <p class="kit-advice">{{ advice.item.advice }}</p>

            <p class="kit-from">
              出自「{{ advice.source.title }}」・
              <RouterLink :to="{ name: 'article', params: { number: advice.source.article } }">
                第 {{ advice.source.article }} 篇
              </RouterLink>
            </p>
          </li>
        </ul>

        <p v-else class="hint">走到的地方該拿的都拿了，也都用得上。</p>

        <p v-if="settledKit.length" class="kit-settled">
          已到手且用得上：{{ settledKit.join('、') }}
        </p>
      </section>

      <section class="panel">
        <h2>接下來</h2>

        <!-- 這是開關不是選項，所以是原生 checkbox 而不是膠囊——照參照檔 2b -->
        <label v-if="skipped.length" class="check-line skipped-toggle">
          <input v-model="includeSkipped" type="checkbox" />
          連你目前位置之前沒勾的 {{ skipped.length }} 件一起顯示
        </label>

        <p v-if="!worthShowing.length" class="status">這周目該做的都勾完了。</p>

        <CollapsibleSection
          v-for="leg in legs"
          :key="leg.key"
          :title="leg.region"
          :count="leg.count"
          :open="isOpen(leg.key, opensByDefault(leg))"
          @toggle="toggle(leg.key, opensByDefault(leg))"
        >
          <template #meta>{{ leg.articles }}</template>

          <div v-for="(stop, i) in leg.stops" :key="`${stop.location}-${i}`">
            <h3 class="stop-name">{{ stop.location }}</h3>
            <PlanEventCard
              v-for="planned in stop.items"
              :key="planned.event.id"
              :event="planned.event"
              :requirements="planned.requirements"
              :placement="planned.placement"
              :titles="progress.eventTitles"
              :completed="false"
              @toggle="progress.toggleCompleted(planned.event)"
            />
          </div>
        </CollapsibleSection>

        <CollapsibleSection
          v-if="openingSteps.length"
          title="開局設定"
          :count="openingSteps.length"
          hint="調速度、選出身、洗點那些。開一次就不用再管，所以勾過任何一件事之後預設收起來。"
          :open="isOpen('opening', done === 0)"
          @toggle="toggle('opening', done === 0)"
        >
          <PlanEventCard
            v-for="planned in openingSteps"
            :key="planned.event.id"
            :event="planned.event"
            :requirements="planned.requirements"
            :placement="planned.placement"
            :titles="progress.eventTitles"
            :completed="false"
            @toggle="progress.toggleCompleted(planned.event)"
          />
        </CollapsibleSection>

        <CollapsibleSection
          v-if="chores.length"
          title="順手的雜事"
          :count="chores.length"
          hint="撿垃圾、走位、練級、雜買賣。不做也不會少東西，想清乾淨再展開。"
          :open="isOpen('chores')"
          @toggle="toggle('chores')"
        >
          <PlanEventCard
            v-for="planned in chores"
            :key="planned.event.id"
            :event="planned.event"
            :requirements="planned.requirements"
            :placement="planned.placement"
            :titles="progress.eventTitles"
            :completed="false"
            @toggle="progress.toggleCompleted(planned.event)"
          />
        </CollapsibleSection>
      </section>

      <section v-if="deferred.length" class="panel">
        <h2>先不用管</h2>

        <CollapsibleSection
          v-if="waiting.length"
          title="等條件到了"
          :count="waiting.length"
          hint="屬性還不夠。回上面把數字填新，條件一到它就會自己跳回待辦，並標上「條件到了，可以回頭做了」——不必自己記。"
          :open="isOpen('waiting')"
          @toggle="toggle('waiting')"
        >
          <PlanEventCard
            v-for="planned in waiting"
            :key="planned.event.id"
            :event="planned.event"
            :requirements="planned.requirements"
            :placement="planned.placement"
            :titles="progress.eventTitles"
            :completed="false"
            @toggle="progress.toggleCompleted(planned.event)"
          />
        </CollapsibleSection>

        <CollapsibleSection
          v-if="remembered.length"
          title="先記著"
          :count="remembered.length"
          hint="攻略叫你記住的位置與人。沒有機器判得出來的條件，所以放這裡，不佔待辦的位置。"
          :open="isOpen('remembered')"
          @toggle="toggle('remembered')"
        >
          <PlanEventCard
            v-for="planned in remembered"
            :key="planned.event.id"
            :event="planned.event"
            :requirements="planned.requirements"
            :placement="planned.placement"
            :titles="progress.eventTitles"
            :completed="false"
            @toggle="progress.toggleCompleted(planned.event)"
          />
        </CollapsibleSection>
      </section>

      <details v-if="progress.completed.length" class="panel">
        <summary class="panel-title">
          <h2>已完成（{{ progress.completed.length }}）</h2>
        </summary>
        <ul class="done-list">
          <li v-for="entry in progress.completed" :key="entry.id">
            <label>
              <input type="checkbox" checked @change="progress.toggleCompleted(entry)" />
              {{ entry.title }}
            </label>
          </li>
        </ul>
      </details>

      <details v-if="excludedByReason.length" class="panel">
        <summary class="panel-title">
          <h2>本周目拿不到（{{ progress.plan.excluded.length }}）</h2>
        </summary>
        <p class="hint">不是靜靜濾掉：攻略寫了但你這裡沒有的，原因列在這。</p>
        <div v-for="[reason, group] in excludedByReason" :key="reason">
          <h3>{{ reasonLabels[reason] }}（{{ group.titles.length }}）</h3>
          <p class="hint">{{ group.message }}</p>
          <ul class="done-list">
            <li v-for="title in group.titles" :key="title">{{ title }}</li>
          </ul>
        </div>
      </details>
    </template>
    </div>
    <!-- /.plan-main /.plan-grid：兩欄的內容照原本的縮排擺著，只在外面包一層 -->
    </div>
  </section>
</template>
