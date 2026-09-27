<script setup lang="ts">
import { computed, onUnmounted, ref, watch } from 'vue'
import { RouterLink, useRoute } from 'vue-router'
import type { Requirement } from '@/api/plan'
import { fetchWuxue, type WuxueCategory, type WuxueRow } from '@/api/wuxue'
import MarkedText from '@/components/MarkedText.vue'
import { findAnchor, keepInView } from '@/lib/keepInView'
import { useAsync } from '@/lib/useAsync'
import { useProgressStore } from '@/stores/progress'

const { data: rows, error, pending } = useAsync(fetchWuxue)

const all = computed(() => rows.value ?? [])

const unimplemented = computed(() => all.value.filter((r) => !r.entry.implemented).length)

/**
 * 存檔裡填過的屬性，只讀不寫。
 *
 * 讀它不會打 API：store 的 watcher 只在存檔被改動時才重問 `/api/plan`，這一頁一個字都
 * 不寫進去。武學是唯讀的圖鑑，不進存檔、不參與待辦計算。
 */
const { save } = useProgressStore()

/**
 * 從搜尋帶過來的關鍵字。
 *
 * 不拿它篩——搜尋那邊比對的是特性、效果與獲取處，這一頁的搜尋框只認名稱，拿來篩會出現
 * 「搜得到卻落地一片空白」。跟配裝表一樣：只標出命中並捲過去。
 */
const url = useRoute()
const asked = computed(() => String(url.query.q ?? '').trim())

/**
 * 搜尋結果點的是哪一部（`#摘星手`）。router 給的 hash 已經解碼過了。
 *
 * 光捲到第一個命中的字不夠：查「鬼手」時，排在摘星手前面的武學獲取處也可能寫著這兩個字。
 */
const anchor = computed(() => url.hash.slice(1))

/** 原表封面總表的順序。篩選按鈕與「依分類排序」都照這個走。 */
const CATEGORIES: WuxueCategory[] = [
  '劍法',
  '刀法',
  '棍法',
  '拳掌',
  '指法',
  '特殊',
  '音律',
  '暗器',
  '功法',
  '絕學',
]

/**
 * 分類 → 那一類的墨色 class。
 *
 * 顏色掛在分類膠囊上，一整欄十種色，捲 375 列時同一類會連成一條色帶。
 *
 * class 走羅馬拼音：全站的 class 都是 ASCII，這裡不破例。
 */
const CATEGORY_INK: Record<WuxueCategory, string> = {
  劍法: 'ink-jian',
  刀法: 'ink-dao',
  棍法: 'ink-gun',
  拳掌: 'ink-quan',
  指法: 'ink-zhi',
  特殊: 'ink-te',
  音律: 'ink-yin',
  暗器: 'ink-an',
  功法: 'ink-gong',
  絕學: 'ink-jue',
}

/** 空字串是「全部」。單選：十顆膠囊全亮就等於沒篩，也看不出自己選了什麼。 */
const category = ref<WuxueCategory | ''>('')

const onlyRecommended = ref(false)
const onlyHighStars = ref(false)
const onlyLearnable = ref(false)
const onlyUnimplemented = ref(false)

/** 就地篩名稱，不動網址也不打 /api/search——這一頁的資料本來就全在手上了。 */
const typed = ref('')

/** 按鈕上的筆數用全部算，不跟著篩選跑；會跳動的數字沒辦法拿來比較。 */
const counts = computed(() => {
  const by = new Map<WuxueCategory, number>()
  for (const row of all.value) by.set(row.entry.category, (by.get(row.entry.category) ?? 0) + 1)
  return by
})

const OPERATORS: Record<Requirement['operator'], string> = {
  AtLeast: '≥',
  AtMost: '≤',
  GreaterThan: '>',
  LessThan: '<',
  EqualTo: '=',
}

/** 拼回原表的寫法（`劍法≥160`）。後端拆成結構是為了能算，畫面上要長回原樣。 */
const spell = (need: Requirement) => `${need.stat}${OPERATORS[need.operator]}${need.value}`

/**
 * 這條條件擋住你了嗎。
 *
 * 沒填過那個屬性一律回 false。這跟後端把 `Unknown` 與 `Unmet` 分得很開是同一個道理：
 * 站不知道你的劍法練到多少，不代表你學不起來——寧可少藏，不要替玩家決定他沒說的事。
 */
function blocks(need: Requirement): boolean {
  const actual = save.stats[need.stat]
  if (actual === undefined) return false

  switch (need.operator) {
    case 'AtLeast':
      return actual < need.value
    case 'AtMost':
      return actual > need.value
    case 'GreaterThan':
      return actual <= need.value
    case 'LessThan':
      return actual >= need.value
    case 'EqualTo':
      return actual !== need.value
  }
}

const filtered = computed(() =>
  all.value.filter((row) => {
    if (category.value && row.entry.category !== category.value) return false
    if (onlyRecommended.value && !row.recommended) return false
    // 未實裝那幾部的星級是 null，`?? 0` 讓它們跟著被篩掉——它們本來就沒有評價
    if (onlyHighStars.value && (row.entry.stars ?? 0) < 5) return false
    if (onlyLearnable.value && (!row.entry.implemented || row.stats.some(blocks))) return false
    if (onlyUnimplemented.value && row.entry.implemented) return false
    if (typed.value.trim() && !row.entry.id.includes(typed.value.trim())) return false

    return true
  }),
)

type SortKey = 'id' | 'category' | 'stars' | 'power'

/** `null` 是原表順序（頁碼＋頁內順序），也就是後端送來的那個順序。 */
const sortBy = ref<SortKey | null>(null)
const descending = ref(false)

/** 星級與威力第一下就給降冪——會去點那兩欄的人要的是「最強的排最上面」。 */
const startsDescending = (key: SortKey) => key === 'stars' || key === 'power'

/** 同一欄點三次：預設方向 → 反向 → 回到原表順序。 */
function sortOn(key: SortKey): void {
  if (sortBy.value !== key) {
    sortBy.value = key
    descending.value = startsDescending(key)
  } else if (descending.value === startsDescending(key)) {
    descending.value = !descending.value
  } else {
    sortBy.value = null
  }
}

const arrow = (key: SortKey) =>
  sortBy.value !== key ? '⇅' : descending.value ? '▼' : '▲'

const ariaSort = (key: SortKey) =>
  sortBy.value !== key ? 'none' : descending.value ? 'descending' : 'ascending'

function rank(row: WuxueRow, key: SortKey): number | string | null {
  switch (key) {
    case 'id':
      return row.entry.id
    case 'category':
      return CATEGORIES.indexOf(row.entry.category)
    case 'stars':
      return row.entry.stars
    case 'power':
      return row.entry.power
  }
}

const shown = computed(() => {
  const key = sortBy.value
  if (!key) return filtered.value

  const sign = descending.value ? -1 : 1

  // sort 是穩定的，所以同分的那些維持原表順序——同為 6 星的劍法照樣照頁碼排
  return [...filtered.value].sort((a, b) => {
    const x = rank(a, key)
    const y = rank(b, key)

    // null 一律排最後，不隨升降冪翻面：「不知道」不是一個很小的數字
    if (x === null || y === null) return x === y ? 0 : x === null ? 1 : -1

    if (typeof x === 'string' || typeof y === 'string') {
      return sign * String(x).localeCompare(String(y), 'zh-Hant')
    }

    return sign * (x - y)
  })
})

/**
 * 目前列出來的這些武學提到、但存檔裡還沒填的屬性。
 *
 * 沒有這一句的話，一個字都沒填的人打開「目前可學」會看到什麼都沒少，然後以為它壞了。
 */
const unfilled = computed(() => {
  const names = new Set<string>()

  for (const row of shown.value) {
    for (const need of row.stats) {
      if (save.stats[need.stat] === undefined) names.add(need.stat)
    }
  }

  return [...names]
})

/** 詳情欄：原表那幾段標籤，沒有的就不佔一行。 */
const details = (row: WuxueRow) =>
  [
    { label: '加成', text: row.entry.bonus },
    { label: '範圍', text: row.entry.range },
    { label: '特性', text: row.entry.trait },
    { label: '效果', text: row.entry.effect },
    { label: '獲取', text: row.entry.source },
  ].filter((line): line is { label: string; text: string } => !!line.text)

const page = ref<HTMLElement | null>(null)

let stopScrolling = () => {}

// 表畫出來之後捲到搜尋結果點的那一部；沒指名的話捲到第一個命中處。只看資料、關鍵字與
// 指名，不看篩選——不然使用者每動一次篩選就被拉回去一次。
watch(
  [rows, asked, anchor],
  () => {
    stopScrolling()

    const root = page.value
    if (!root) return

    const target =
      (anchor.value && findAnchor(root, anchor.value)) ||
      (asked.value && root.querySelector('mark.hit'))
    if (target) stopScrolling = keepInView(target, root)
  },
  { flush: 'post' },
)

onUnmounted(() => stopScrolling())
</script>

<template>
  <section ref="page">
    <header class="page-head">
      <!-- 數字由實際筆數算出來，不寫死：跟封面總表的 375／26 對不上就是謄漏了。「列出」跟著篩選跑，前兩個不動 -->
      <p class="eyebrow">全 {{ all.length }} 部・未實裝 {{ unimplemented }} 部・列出 {{ shown.length }} 部</p>
      <h1>武學列表</h1>
      <p class="lede">
        全遊戲的劍法、功法與絕學都在這裡，包含攻略沒推薦的——想自己配就得看得到全部。
        只要終局該帶的那一份，去<RouterLink :to="{ name: 'loadout' }">配裝表</RouterLink>。
      </p>
    </header>

    <p v-if="asked" class="coverage">從搜尋過來的：「{{ asked }}」已經標出來了。</p>

    <div class="panel panel-filter">
      <div class="field">
        <span class="field-label">分類</span>
        <!-- 膠囊要包一層，不然會被 .field > label 的 display:block 撐成整行 -->
        <div class="chip-row">
          <label class="choice-chip">
            <input v-model="category" type="radio" value="" />
            全部 {{ all.length }}
          </label>
          <label v-for="known in CATEGORIES" :key="known" class="choice-chip">
            <input v-model="category" type="radio" :value="known" />
            {{ known }} {{ counts.get(known) ?? 0 }}
          </label>
        </div>
      </div>

      <div class="filter-row">
        <label class="check-line">
          <input v-model="onlyRecommended" type="checkbox" />
          攻略推薦
        </label>
        <label class="check-line">
          <input v-model="onlyHighStars" type="checkbox" />
          5★ 以上
        </label>
        <label class="check-line">
          <input v-model="onlyLearnable" type="checkbox" />
          目前可學
        </label>
        <label class="check-line">
          <input v-model="onlyUnimplemented" type="checkbox" />
          未實裝
        </label>

        <span class="name-search">
          <span class="name-search-glyph" aria-hidden="true">⌕</span>
          <input v-model="typed" type="search" aria-label="搜武學名稱" placeholder="搜武學名稱" />
        </span>
      </div>

      <p v-if="onlyRecommended" class="hint">
        「攻略推薦」是這部武學也收在配裝表裡。沒有這個標不等於不推薦——配裝表是一份終局的
        策展清單，不是對每一部武學的評價。
      </p>

      <p v-if="onlyLearnable" class="hint">
        只藏「你填過的屬性明確不夠」的那些。沒填過的屬性不算擋住你，「特性·佛家根基」這種
        沒有數值的前提也不擋。未實裝的那 {{ unimplemented }} 部一律不列。
      </p>

      <p v-if="onlyLearnable && unfilled.length" class="hint">
        還沒填的屬性：{{ unfilled.slice(0, 8).join('、')
        }}<template v-if="unfilled.length > 8">…等 {{ unfilled.length }} 項</template>。到<RouterLink
          :to="{ name: 'plan' }"
          >進度追蹤</RouterLink
        >的存檔設定填過之後，這個篩選才算得動。
      </p>
    </div>

    <p v-if="pending" class="status">讀取中…</p>

    <p v-else-if="error" class="status status-error">讀不到武學列表：{{ error }}</p>

    <template v-else>
      <p v-if="!shown.length" class="status">
        這個條件下一部都沒有——把上面的條件放寬看看。
      </p>

      <template v-else>
        <p class="table-scroll-hint">← 表格可橫向滑動，分類與名稱兩欄會固定</p>

        <div class="ink-table-wrap">
          <table class="ink-table">
            <thead>
              <tr>
                <th class="col-cat" :aria-sort="ariaSort('category')">
                  <button type="button" class="sort-head" @click="sortOn('category')">
                    分類<span class="sort-mark">{{ arrow('category') }}</span>
                  </button>
                </th>
                <th class="col-name" :aria-sort="ariaSort('id')">
                  <button type="button" class="sort-head" @click="sortOn('id')">
                    名稱<span class="sort-mark">{{ arrow('id') }}</span>
                  </button>
                </th>
                <th class="col-stars" :aria-sort="ariaSort('stars')">
                  <button type="button" class="sort-head" @click="sortOn('stars')">
                    星級<span class="sort-mark">{{ arrow('stars') }}</span>
                  </button>
                </th>
                <th class="col-power" :aria-sort="ariaSort('power')">
                  <button type="button" class="sort-head" @click="sortOn('power')">
                    威力<span class="sort-mark">{{ arrow('power') }}</span>
                  </button>
                </th>
                <th class="col-detail">武學詳情</th>
              </tr>
            </thead>

            <tbody>
              <!-- id 讓搜尋結果連得進來（#摘星手），指名的那一列另外標出來 -->
              <tr
                v-for="row in shown"
                :id="row.entry.id"
                :key="row.entry.id"
                :class="{
                  'row-unimplemented': !row.entry.implemented,
                  'is-target': row.entry.id === anchor,
                }"
              >
                <td class="col-cat">
                  <span class="cat-pill" :class="CATEGORY_INK[row.entry.category]">{{
                    row.entry.category
                  }}</span>
                </td>

                <td class="col-name">
                  <div class="wuxue-head">
                    <span class="wuxue-name">
                      <MarkedText :text="row.entry.id" :query="asked" />
                    </span>
                    <span v-if="row.recommended" class="tag tag-good">攻略推薦</span>
                    <span v-if="!row.entry.implemented" class="tag">未實裝</span>
                  </div>

                  <p v-if="row.stats.length || row.notes.length" class="wuxue-reqs">
                    <span
                      v-for="need in row.stats"
                      :key="`${need.stat}${need.operator}${need.value}`"
                      class="tag tag-req"
                      :class="{ 'tag-blocked': blocks(need) }"
                      >{{ spell(need) }}</span
                    >
                    <!-- 沒有數值的前提照原文登，畫得出來但不參與計算 -->
                    <span v-for="note in row.notes" :key="note" class="tag tag-req">{{ note }}</span>
                  </p>
                </td>

                <td class="col-stars">
                  <span v-if="row.entry.stars" class="star-cell"
                    ><span class="star-mark" aria-hidden="true">★</span>{{ row.entry.stars }}</span
                  >
                  <span v-else class="cell-blank">—</span>
                </td>

                <!-- 威力 0（心法、絕學多半如此）跟 null（未實裝）畫面上都是「—」，
                     但排序看的是原值，不能在這裡折成同一個數字 -->
                <td class="col-power">
                  <span v-if="row.entry.power">{{ row.entry.power }}</span>
                  <span v-else class="cell-blank">—</span>
                </td>

                <td class="col-detail">
                  <p v-for="line in details(row)" :key="line.label" class="wuxue-line">
                    <span class="wuxue-label">【{{ line.label }}】</span>
                    <MarkedText :text="line.text" :query="asked" />
                  </p>
                </td>
              </tr>
            </tbody>
          </table>
        </div>
      </template>
    </template>
  </section>
</template>
