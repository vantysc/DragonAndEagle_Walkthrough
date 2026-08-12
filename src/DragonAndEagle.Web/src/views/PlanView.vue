<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import type { ExclusionReason, MoralityCheckpointStatus } from '@/api/plan'
import PlanEventCard from '@/components/PlanEventCard.vue'
import { useProgressStore } from '@/stores/progress'

const progress = useProgressStore()

onMounted(() => progress.load())

// 剛開始用的人先看到設定；已經在走的人不必每次都被那一坨表單擋著
const setupOpen = ref(progress.save.completed.length === 0)

const PAGE = 12
const shown = ref(PAGE)
const includeSkipped = ref(false)

const position = computed(() => progress.plan?.position ?? { order: 0, region: '' })
const upcoming = computed(() => progress.plan?.upcoming ?? [])

/** 待辦預設只往前看。位置之前沒勾的多半是真的略過了，該提醒的已經在錯過警告裡。 */
const ahead = computed(() => upcoming.value.filter((p) => p.event.order >= position.value.order))
const skipped = computed(() => upcoming.value.filter((p) => p.event.order < position.value.order))

const todo = computed(() => (includeSkipped.value ? upcoming.value : ahead.value))
const visible = computed(() => todo.value.slice(0, shown.value))

const done = computed(() => progress.completed.length)
const total = computed(() => done.value + upcoming.value.length)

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

    <details class="panel" :open="setupOpen">
      <summary class="panel-title">存檔設定</summary>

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

      <div v-if="progress.knownRoutes.length" class="field">
        <span class="field-label">已選路線</span>
        <label v-for="route in progress.knownRoutes" :key="route" class="choice-chip">
          <input
            type="checkbox"
            :checked="progress.save.routes.includes(route)"
            @change="progress.toggleRoute(route)"
          />
          {{ route }}
        </label>
        <p class="hint">都不選就兩邊都列出來——分岔多半在中期，還沒選定前不該先藏掉。</p>
      </div>

      <div class="field">
        <span class="field-label">目前屬性</span>
        <div class="stats">
          <label v-for="stat in progress.statFields" :key="stat">
            <span>{{ stat }}</span>
            <input
              type="number"
              :value="statValue(stat)"
              placeholder="未填"
              @input="onStatInput(stat, ($event.target as HTMLInputElement).value)"
            />
          </label>
        </div>
        <p class="hint">留白是「還沒填」，跟填 0 不一樣：沒填的條件會顯示成無從判斷。</p>
      </div>

      <button type="button" class="danger-button" @click="onReset">重來一局</button>
    </details>

    <p v-if="progress.error" class="status status-error">算不出計畫：{{ progress.error }}</p>

    <p v-else-if="!progress.plan" class="status">讀取中…</p>

    <template v-else>
      <dl class="scoreboard">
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
          <dd>{{ progress.plan.morality.currentMorality ?? '未填' }}</dd>
        </div>
      </dl>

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

      <section class="panel">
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

      <section class="panel">
        <h2>接下來</h2>

        <p v-if="skipped.length" class="field">
          <label class="choice-chip skipped-toggle">
            <input v-model="includeSkipped" type="checkbox" />
            連你目前位置之前沒勾的 {{ skipped.length }} 件一起顯示
          </label>
        </p>

        <p v-if="!todo.length" class="status">這周目該做的都勾完了。</p>

        <PlanEventCard
          v-for="planned in visible"
          :key="planned.event.id"
          :event="planned.event"
          :requirements="planned.requirements"
          :titles="progress.eventTitles"
          :completed="false"
          @toggle="progress.toggleCompleted(planned.event)"
        />

        <button
          v-if="todo.length > visible.length"
          type="button"
          class="more-button"
          @click="shown += PAGE"
        >
          再顯示 {{ Math.min(PAGE, todo.length - visible.length) }} 件（還有
          {{ todo.length - visible.length }} 件）
        </button>
      </section>

      <details v-if="progress.completed.length" class="panel">
        <summary class="panel-title">已完成（{{ progress.completed.length }}）</summary>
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
        <summary class="panel-title">本周目拿不到（{{ progress.plan.excluded.length }}）</summary>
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
  </section>
</template>
