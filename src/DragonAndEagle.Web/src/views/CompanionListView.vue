<script setup lang="ts">
import { computed, onUnmounted, ref, watch } from 'vue'
import { RouterLink, useRoute } from 'vue-router'
import {
  fetchCompanions,
  type CompanionJoin,
  type CompanionRow,
  type CompanionSkill,
} from '@/api/companions'
import MarkedText from '@/components/MarkedText.vue'
import { keepInView } from '@/lib/keepInView'
import { useAsync } from '@/lib/useAsync'
import { useProgressStore } from '@/stores/progress'

const { data: rows, error, pending } = useAsync(fetchCompanions)

const all = computed(() => rows.value ?? [])

const unrecruitable = computed(() => all.value.filter((r) => !r.entry.recruitable).length)

/**
 * 進度追蹤的存檔，只讀不寫。
 *
 * 「已招募」全是從這裡算出來的：勾過的事件與分歧上記下的選擇。這一頁不另外開一個
 * 讓玩家手動勾「招到了」的地方——攻略不該變成另一份要自己記的清單。
 */
const { save, isCompleted } = useProgressStore()

/**
 * 從搜尋帶過來的關鍵字。
 *
 * 不拿它篩——搜尋那邊比對的是身份、小傳、特性與入隊方法，這一頁的搜尋框只認名字，拿來篩
 * 會出現「搜得到卻落地一片空白」。跟武學列表一樣：只標出命中並捲過去。
 */
const url = useRoute()
const asked = computed(() => String(url.query.q ?? '').trim())

/**
 * 原帖封面的順序。篩選按鈕與「依路線排序」都照這個走。
 *
 * 不拿詞彙表的順序：那份是給存檔設定用的，跟原帖分組的順序不一樣，對照原表時會亂。
 */
const ROUTES = [
  '破廟線',
  '羽衣線',
  '金烏線',
  '少林寺線',
  '全真線',
  '衡山線',
  '東書線',
  '西博線',
  '北孤線',
  '小江東線',
]

/** 標記膠囊。都只照原表的字面，唯一的例外是攻略推薦——那是站上 22 篇明講好用的。 */
const MARKS = [
  { label: '攻略推薦', test: (row: CompanionRow) => row.recommend !== null },
  { label: '湊數隊友', test: (row: CompanionRow) => row.entry.filler },
  { label: '會離隊', test: (row: CompanionRow) => row.entry.leaves },
  { label: '無法入隊', test: (row: CompanionRow) => !row.entry.recruitable },
  { label: '圖鑑外', test: (row: CompanionRow) => row.entry.outsideCodex },
]

/** 空字串是「全部」。兩排都是單選：全亮就等於沒篩，也看不出自己選了什麼。 */
const route = ref('')
const mark = ref('')

const onlyUnrecruited = ref(false)

/** 就地篩名字，不動網址也不打 /api/search——這一頁的資料本來就全在手上了。 */
const typed = ref('')

/** 按鈕上的人數用全部算，不跟著篩選跑；會跳動的數字沒辦法拿來比較。 */
const routeCounts = computed(() => {
  const by = new Map<string, number>()
  for (const row of all.value) {
    for (const known of row.entry.routes) by.set(known, (by.get(known) ?? 0) + 1)
  }
  return by
})

const markCounts = computed(
  () => new Map(MARKS.map(({ label, test }) => [label, all.value.filter(test).length])),
)

/**
 * 照存檔算得出來的「已招募」。
 *
 * 落在分歧上的看玩家記下的選擇，每個選項都給得到的看那則事件勾了沒有。對不上任何事件的
 * 人 `joins` 是空的，永遠算不成已招募——站不知道，不等於你沒招到。
 */
const recruited = (row: CompanionRow) =>
  row.joins.some(
    (join) => save.unlocks.includes(join.unlock) || (!join.branch && isCompleted(join.eventId)),
  )

/** 入隊事件對得上的人數。只有這些人會被「只看還沒招募的」藏起來。 */
const trackable = computed(() => all.value.filter((row) => row.joins.length > 0).length)

/** 姓名框認的是名字、稱號與別名。原文裡「鬼手」「夜妹子」這類叫法比本名還常見。 */
const named = (row: CompanionRow, text: string) =>
  [row.entry.id, row.entry.title ?? '', ...row.entry.aliases].some((name) => name.includes(text))

const filtered = computed(() => {
  const text = typed.value.trim()
  const marked = MARKS.find((m) => m.label === mark.value)

  return all.value.filter((row) => {
    if (route.value && !row.entry.routes.includes(route.value)) return false
    if (marked && !marked.test(row)) return false
    if (onlyUnrecruited.value && recruited(row)) return false
    if (text && !named(row, text)) return false

    return true
  })
})

type SortKey = 'route' | 'name'

/** `null` 是原表順序（頁碼＋頁內順序），也就是後端送來的那個順序。 */
const sortBy = ref<SortKey | null>(null)
const descending = ref(false)

/** 同一欄點三次：升冪 → 降冪 → 回到原表順序。 */
function sortOn(key: SortKey): void {
  if (sortBy.value !== key) {
    sortBy.value = key
    descending.value = false
  } else if (!descending.value) {
    descending.value = true
  } else {
    sortBy.value = null
  }
}

const arrow = (key: SortKey) =>
  sortBy.value !== key ? '⇅' : descending.value ? '▼' : '▲'

const ariaSort = (key: SortKey) =>
  sortBy.value !== key ? 'none' : descending.value ? 'descending' : 'ascending'

/** 跨線的人照排最前面的那條線算。封面上沒有的線（不該出現）排到最後。 */
function routeRank(row: CompanionRow): number {
  const at = row.entry.routes.map((known) => ROUTES.indexOf(known)).filter((i) => i >= 0)
  return at.length ? Math.min(...at) : ROUTES.length
}

const shown = computed(() => {
  const key = sortBy.value
  if (!key) return filtered.value

  const sign = descending.value ? -1 : 1

  // sort 是穩定的，所以同一條線的人維持原表順序
  return [...filtered.value].sort((a, b) =>
    key === 'route'
      ? sign * (routeRank(a) - routeRank(b))
      : sign * a.entry.id.localeCompare(b.entry.id, 'zh-Hant'),
  )
})

/** 名字底下那一疊標籤。已招募帶勾，跟同樣是苔綠的攻略推薦分得開。 */
function tags(row: CompanionRow): { label: string; ink: string }[] {
  return [
    ...(row.recommend ? [{ label: '攻略推薦', ink: 'tag-good' }] : []),
    ...(recruited(row) ? [{ label: '✓ 已招募', ink: 'tag-good' }] : []),
    ...(row.entry.leaves ? [{ label: '會離隊', ink: 'tag-danger' }] : []),
    ...(row.entry.filler ? [{ label: '湊數', ink: '' }] : []),
    ...(!row.entry.recruitable ? [{ label: '無法入隊', ink: '' }] : []),
    ...(row.entry.outsideCodex ? [{ label: '圖鑑外', ink: '' }] : []),
  ]
}

/** 同一則事件給好幾個 unlock（入隊又歸隊）時只列一次，連結指的是同一個地方。 */
const eventsOf = (row: CompanionRow): CompanionJoin[] =>
  row.joins.filter((join, at) => row.joins.findIndex((j) => j.eventId === join.eventId) === at)

/**
 * 詳情欄裡「一串東西，加上原表寫在旁邊的一句話」的那幾行。
 *
 * 有清單時那句話收在後面的括號裡；沒有清單時它就是整行（「無戰鬥特性」）。兩樣都沒有
 * 的就不佔一行——招不到的那幾位連數值都沒有。
 */
interface ListLine {
  label: string
  text: string
  aside: string | null
}

const present = (line: ListLine) => !!line.text || !!line.aside

const spellSkill = ({ stars, name, note }: CompanionSkill) =>
  `${stars ? `${stars}★` : ''}${name}${note ? `（${note}）` : ''}`

const listsOf = (row: CompanionRow): ListLine[] =>
  [
    {
      label: '特性',
      text: row.entry.traits.map((trait) => `${trait.name}：${trait.effect}`).join('；'),
      aside: row.entry.traitsNote,
    },
    { label: '武功', text: row.entry.wuxue.map(spellSkill).join('、'), aside: row.entry.wuxueNote },
  ].filter(present)

/** 原表數值格的頭兩行。之後的是技藝，每個人有的不一樣。 */
const BASE_STATS = new Set(['等級', '氣血', '內力', '攻擊', '防禦', '臂力', '定力', '身法', '悟性', '根骨', '道德'])

const statLine = (row: CompanionRow, base: boolean) =>
  Object.entries(row.entry.stats)
    .filter(([name]) => BASE_STATS.has(name) === base)
    .map(([name, value]) => `${name} ${value}`)
    .join('　')

/** 原表的旁註（「這是他最高的技法了…」）講的都是技藝那一行。 */
const statsOf = (row: CompanionRow): ListLine[] =>
  [
    { label: '數值', text: statLine(row, true), aside: null },
    { label: '技藝', text: statLine(row, false), aside: row.entry.statsNote },
  ].filter(present)

/** 身份那一行：原表散在三格裡，這裡併成一行小字，缺的就不佔位。 */
const profileOf = (row: CompanionRow) =>
  [
    row.entry.identity,
    row.entry.age && `年齡 ${row.entry.age}`,
    row.entry.stance && `立場 ${row.entry.stance}`,
  ]
    .filter(Boolean)
    .join('・')

const page = ref<HTMLElement | null>(null)

let stopScrolling = () => {}

// 表畫出來之後捲到第一個命中處。只看資料與關鍵字，不看篩選——不然使用者每動一次篩選
// 就被拉回去一次。
watch(
  [rows, asked],
  () => {
    stopScrolling()

    const root = page.value
    if (!root || !asked.value) return

    const hit = root.querySelector('mark.hit')
    if (hit) stopScrolling = keepInView(hit, root)
  },
  { flush: 'post' },
)

onUnmounted(() => stopScrolling())
</script>

<template>
  <section ref="page">
    <header class="page-head">
      <!-- 數字由實際筆數算出來，不寫死：跟原帖的 100 名對不上就是謄漏了 -->
      <p class="eyebrow">全 {{ all.length }} 名・無法入隊 {{ unrecruitable }} 名</p>
      <h1>隊友列表</h1>
      <p class="lede">
        誰在哪條線、怎麼招、帶什麼特性與武功，一頁看完。已經招到誰，照你在<RouterLink
          :to="{ name: 'plan' }"
          >進度追蹤</RouterLink
        >勾過的事件算。圖示與資料取自 TapTap @臨崖攻略組<a
          href="https://www.taptap.cn/moment/704438361229623792"
          rel="noreferrer"
          target="_blank"
          >〈隊友篇〉</a
        >。
      </p>
    </header>

    <p v-if="asked" class="coverage">從搜尋過來的：「{{ asked }}」已經標出來了。</p>

    <div class="panel panel-filter">
      <div class="field">
        <span class="field-label">路線</span>
        <!-- 膠囊要包一層，不然會被 .field > label 的 display:block 撐成整行 -->
        <div class="chip-row">
          <label class="choice-chip">
            <input v-model="route" type="radio" value="" />
            全部 {{ all.length }}
          </label>
          <label v-for="known in ROUTES" :key="known" class="choice-chip">
            <input v-model="route" type="radio" :value="known" />
            {{ known }} {{ routeCounts.get(known) ?? 0 }}
          </label>
        </div>
      </div>

      <div class="field">
        <span class="field-label">標記</span>
        <div class="chip-row">
          <label class="choice-chip">
            <input v-model="mark" type="radio" value="" />
            全部
          </label>
          <label v-for="known in MARKS" :key="known.label" class="choice-chip">
            <input v-model="mark" type="radio" :value="known.label" />
            {{ known.label }} {{ markCounts.get(known.label) ?? 0 }}
          </label>
        </div>
      </div>

      <div class="filter-row">
        <label class="check-line">
          <input v-model="onlyUnrecruited" type="checkbox" />
          只看還沒招募的
        </label>

        <span class="name-search">
          <span class="name-search-glyph" aria-hidden="true">⌕</span>
          <input v-model="typed" type="search" aria-label="搜隊友姓名" placeholder="搜姓名或別名" />
        </span>
      </div>

      <p v-if="mark === '攻略推薦'" class="hint">
        「攻略推薦」是站上 22 篇攻略明講好用的人，每一位都附上原句與出處。沒有這個標不等於
        不好用——攻略沒提到的人，這裡不替攻略補評語。
      </p>

      <p v-if="onlyUnrecruited" class="hint">
        已招募是照<RouterLink :to="{ name: 'plan' }">進度追蹤</RouterLink>裡勾過的事件與分歧選擇算的。
        {{ all.length }} 名裡只有 {{ trackable }} 名的入隊事件對得上；其餘的人算不出來，一律留著——
        寧可多列，也不要把你還沒招的人藏掉。
      </p>
    </div>

    <p v-if="pending" class="status">讀取中…</p>

    <p v-else-if="error" class="status status-error">讀不到隊友列表：{{ error }}</p>

    <template v-else>
      <p v-if="!shown.length" class="status">這個條件下一名都沒有——把上面的條件放寬看看。</p>

      <div v-else class="mate-table-wrap">
        <table class="mate-table">
          <thead>
            <tr>
              <th class="mate-col-portrait">圖示</th>
              <th class="mate-col-route" :aria-sort="ariaSort('route')">
                <button type="button" class="sort-head" @click="sortOn('route')">
                  路線<span class="sort-mark">{{ arrow('route') }}</span>
                </button>
              </th>
              <th class="mate-col-name" :aria-sort="ariaSort('name')">
                <button type="button" class="sort-head" @click="sortOn('name')">
                  姓名<span class="sort-mark">{{ arrow('name') }}</span>
                </button>
              </th>
              <th class="mate-col-detail">隊友詳情</th>
            </tr>
          </thead>

          <tbody>
            <tr v-for="row in shown" :key="row.entry.id">
              <td class="mate-col-portrait">
                <!-- 路徑由頁碼與列號算出來，一個人不可能對到別人的圖 -->
                <img
                  class="mate-portrait"
                  :src="`/${row.entry.portrait}`"
                  :alt="row.entry.id"
                  width="56"
                  height="56"
                  loading="lazy"
                />
              </td>

              <td class="mate-col-route">
                <span class="mate-routes">
                  <span v-for="known in row.entry.routes" :key="known" class="tag tag-route">{{
                    known
                  }}</span>
                </span>
              </td>

              <td class="mate-col-name">
                <p v-if="row.entry.title" class="mate-title">
                  <MarkedText :text="row.entry.title" :query="asked" />
                </p>
                <p class="mate-name"><MarkedText :text="row.entry.id" :query="asked" /></p>
                <p v-if="row.entry.aliases.length" class="mate-aliases">
                  又名 <MarkedText :text="row.entry.aliases.join('、')" :query="asked" />
                </p>
                <p v-if="tags(row).length" class="mate-tags">
                  <span v-for="tag in tags(row)" :key="tag.label" class="tag" :class="tag.ink">{{
                    tag.label
                  }}</span>
                </p>
              </td>

              <td class="mate-col-detail">
                <p class="mate-line">
                  <span class="mate-label">【入隊】</span>
                  <MarkedText :text="row.entry.join" :query="asked" />
                </p>

                <p v-if="row.entry.note" class="mate-note">
                  ※ <MarkedText :text="row.entry.note" :query="asked" />
                </p>

                <p v-if="row.joins.length" class="kit-from">
                  對應事件：<template v-for="(join, at) in eventsOf(row)" :key="join.eventId"
                    ><template v-if="at">；</template>「{{ join.eventTitle }}」・<RouterLink
                      :to="{ name: 'article', params: { number: join.article } }"
                      >第 {{ join.article }} 篇</RouterLink
                    ></template
                  >
                </p>

                <blockquote v-if="row.recommend" class="mate-recommend">
                  <p class="mate-quote">
                    <span class="mate-label">【攻略推薦】</span>「<MarkedText
                      :text="row.recommend.quote"
                      :query="asked"
                    />」
                  </p>
                  <p class="kit-from">
                    出自「{{ row.recommend.eventTitle }}」・<RouterLink
                      :to="{ name: 'article', params: { number: row.recommend.article } }"
                      >第 {{ row.recommend.article }} 篇</RouterLink
                    >
                  </p>
                </blockquote>

                <p v-for="line in listsOf(row)" :key="line.label" class="mate-line">
                  <span class="mate-label">【{{ line.label }}】</span>
                  <template v-if="line.text">
                    <MarkedText :text="line.text" :query="asked" />
                    <span v-if="line.aside" class="mate-aside">（{{ line.aside }}）</span>
                  </template>
                  <span v-else class="mate-aside">{{ line.aside }}</span>
                </p>

                <!-- 數值只拿來看，不參與任何計算，所以縮成小字放在後面 -->
                <p v-for="line in statsOf(row)" :key="line.label" class="mate-stats">
                  <span class="mate-label">【{{ line.label }}】</span>
                  <template v-if="line.text"
                    >{{ line.text
                    }}<span v-if="line.aside" class="mate-aside">（{{ line.aside }}）</span></template
                  >
                  <span v-else class="mate-aside">{{ line.aside }}</span>
                </p>

                <p v-if="profileOf(row)" class="mate-profile">
                  <MarkedText :text="profileOf(row)" :query="asked" />
                </p>

                <p v-if="row.entry.bio" class="mate-profile">
                  【小傳】<MarkedText :text="row.entry.bio" :query="asked" />
                </p>
              </td>
            </tr>
          </tbody>
        </table>
      </div>
    </template>
  </section>
</template>
