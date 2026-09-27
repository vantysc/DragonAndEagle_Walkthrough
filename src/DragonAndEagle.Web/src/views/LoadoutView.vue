<script setup lang="ts">
import { computed, onUnmounted, ref, watch } from 'vue'
import { RouterLink, useRoute } from 'vue-router'
import { fetchLoadout, fetchVocabulary, type LoadoutCategory } from '@/api/plan'
import MarkedText from '@/components/MarkedText.vue'
import { findAnchor, keepInView } from '@/lib/keepInView'
import { useAsync } from '@/lib/useAsync'

const { data: rows, error, pending } = useAsync(fetchLoadout)
const { data: vocabulary } = useAsync(fetchVocabulary)

const knownRoutes = computed(() => vocabulary.value?.routes ?? [])

/** 從搜尋帶過來的關鍵字。這一頁沒有自己的搜尋框，`?q=` 只是用來標出命中並捲過去。 */
const url = useRoute()
const asked = computed(() => String(url.query.q ?? '').trim())

/**
 * 搜尋結果點的是哪一件（`#銅鈴鐺`）。router 給的 hash 已經解碼過了。
 *
 * 光捲到第一個命中的字不夠：查「大黃狗」時，排在銅鈴鐺前面的東西說明裡也可能寫著這三個字。
 */
const anchor = computed(() => url.hash.slice(1))

/** 空陣列是「不分路線，全部列出來」。可以同時挑幾條——比一週目走得到的還多也無所謂。 */
const picked = ref<string[]>([])

// 使用者要的是「這週目最後該帶什麼」，所以預設就是終局那一份；過渡期的東西要自己打開。
// 但從搜尋過來時不能這樣：命中的若是過渡期的東西，落地會是一片空白，看起來像搜尋在騙人。
const endgameOnly = ref(!asked.value)

const shown = computed(() =>
  (rows.value ?? []).filter(
    ({ item }) =>
      (!endgameOnly.value || item.endgame) &&
      // 通用的東西不管選哪條線都要留著
      (picked.value.length === 0 ||
        item.routes.length === 0 ||
        item.routes.some((known) => picked.value.includes(known))),
  ),
)

/** 固定順序：先講學什麼（根基在前），再講穿什麼，最後是特性與吃的。 */
const CATEGORIES: LoadoutCategory[] = ['心法', '武功', '裝備', '特性', '食譜']

const groups = computed(() =>
  CATEGORIES.map((category) => ({
    category,
    items: shown.value.filter((e) => e.item.category === category),
  })).filter((group) => group.items.length > 0),
)

/**
 * 有東西、但被目前的條件整類篩光的類別。
 *
 * 沉默的空白會被讀成「這一類沒有推薦」。實際上多半是還沒謄寫到：終局的特性要看
 * 第 15 篇之後那幾條路線，前五篇拿得到的六個特性都是過渡或啟用用的。
 */
const emptied = computed(() => {
  const left = new Set(shown.value.map((e) => e.item.category))
  const had = new Set((rows.value ?? []).map((e) => e.item.category))

  return CATEGORIES.filter((category) => had.has(category) && !left.has(category))
})

const page = ref<HTMLElement | null>(null)

let stopScrolling = () => {}

// 表畫出來之後捲到搜尋結果點的那一件；沒指名的話捲到第一個命中處。只看資料、關鍵字與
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
      <h1>配裝表</h1>
      <p class="lede">
        攻略推薦的心法、招式、裝備與特性，連同它帶什麼特性、什麼時候才用得上。要照你目前
        的進度看該先處理哪幾件，到<RouterLink :to="{ name: 'plan' }">進度追蹤</RouterLink>。
      </p>
    </header>

    <p v-if="asked" class="coverage">
      從搜尋過來的：「{{ asked }}」已經標出來了。「只看終局配置」先幫你關掉，免得命中的
      東西剛好被篩掉。
    </p>

    <div class="panel panel-filter">
      <div v-if="knownRoutes.length" class="field">
        <span class="field-label">路線</span>
        <!-- 膠囊要包一層，不然會被 .field > label 的 display:block 撐成整行 -->
        <div class="chip-row">
          <label v-for="known in knownRoutes" :key="known" class="choice-chip">
            <input v-model="picked" type="checkbox" :value="known" />
            {{ known }}
          </label>
        </div>
        <p class="hint">都不選就全部列出來；選了之後只留通用的，加上那幾條線專屬的。</p>
      </div>

      <label class="check-line">
        <input v-model="endgameOnly" type="checkbox" />
        只看終局配置
      </label>
      <p class="hint">關掉會連過渡期用的東西（大夏劍、桃木劍那些）一起列出來。</p>
    </div>

    <p v-if="pending" class="status">讀取中…</p>

    <p v-else-if="error" class="status status-error">讀不到配裝表：{{ error }}</p>

    <template v-else>
      <p v-if="!groups.length" class="status">
        這個條件下沒有東西——這條路線沒有專屬的配裝，把上面的條件放寬看看。
      </p>

      <p v-else-if="emptied.length" class="coverage">
        目前的條件下一件{{ emptied.join('、') }}都沒有。整份表裡是有的，只是全被上面那兩個
        條件篩掉了——把篩選放寬就看得到。
      </p>

      <section v-for="group in groups" :key="group.category" class="panel">
        <h2 class="kit-cat">
          <span class="kit-cat-name">{{ group.category }}</span>
          <span class="count-pill">{{ group.items.length }}</span>
        </h2>

        <ul class="kit-list">
          <!-- id 讓搜尋結果連得進來（#銅鈴鐺），指名的那一件另外標出來 -->
          <li
            v-for="entry in group.items"
            :id="entry.item.id"
            :key="entry.item.id"
            class="kit"
            :class="{ 'is-target': entry.item.id === anchor }"
          >
            <p class="kit-head">
              <span class="kit-name"><MarkedText :text="entry.item.id" :query="asked" /></span>
              <span v-if="entry.item.endgame" class="tag tag-good">帶到最後</span>
              <span v-for="known in entry.item.routes" :key="known" class="tag tag-route">
                {{ known }}
              </span>
              <span v-for="need in entry.item.requires" :key="need" class="tag tag-req">
                {{ need }}
              </span>
            </p>

            <p v-if="entry.item.trait" class="kit-trait">
              <MarkedText :text="entry.item.trait" :query="asked" />
            </p>

            <p class="kit-advice"><MarkedText :text="entry.item.advice" :query="asked" /></p>

            <p class="kit-from">
              出自「{{ entry.sourceTitle }}」・
              <RouterLink :to="{ name: 'article', params: { number: entry.sourceArticle } }">
                第 {{ entry.sourceArticle }} 篇
              </RouterLink>
            </p>
          </li>
        </ul>
      </section>
    </template>
  </section>
</template>
