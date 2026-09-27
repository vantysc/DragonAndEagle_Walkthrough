<script setup lang="ts">
import { computed, onUnmounted, ref, watch } from 'vue'
import { RouterLink, useRoute, useRouter } from 'vue-router'
import type { CompanionRow } from '@/api/companions'
import { searchGuide, type ArticleHit } from '@/api/search'
import CollapsibleSection from '@/components/CollapsibleSection.vue'
import { useAsync } from '@/lib/useAsync'

const route = useRoute()
const router = useRouter()

/** 網址就是狀態：/search?q=鬼手 可以收藏、可以上一頁。 */
const queryInWaiting = computed(() => String(route.query.q ?? ''))

// 輸入框綁本地的，不要每打一個字就動網址
const typed = ref(queryInWaiting.value)

// 從別的地方帶著 ?q= 進來（或按上一頁）時，輸入框要跟著換
watch(queryInWaiting, (value) => {
  if (value !== typed.value) typed.value = value
})

let timer: ReturnType<typeof setTimeout> | undefined

watch(typed, (value) => {
  clearTimeout(timer)
  timer = setTimeout(() => {
    if (value === queryInWaiting.value) return
    // replace 不是 push：不然打一個字就多一筆歷史，按上一頁要按十幾次才回得去
    router.replace({ name: 'search', query: value ? { q: value } : {} })
  }, 250)
})

onUnmounted(() => clearTimeout(timer))

// useAsync 用 watchEffect，會追蹤 route.query，所以網址一換就自動重搜。
// 先發的請求後回來也已經處理掉了。
const { data, error, pending } = useAsync(() => searchGuide(queryInWaiting.value))

const asked = computed(() => queryInWaiting.value.trim())
const results = computed(() => data.value)

const total = computed(() => {
  const r = results.value
  return r ? r.articles.length + r.wuxue.length + r.companions.length + r.loadout.length : 0
})

interface ArticleGroup {
  article: number
  title: string
  hits: ArticleHit[]
  open: boolean
}

/**
 * 原文命中依篇分組，由前往後展開到累計約 12 段為止。
 *
 * 查「妙手空空」整頁全開，查「道德」只開前一兩篇。展開是一篇一次——沒有「再顯示 N 件」
 * 那種一次多幾筆的按鈕，那只會讓人一直點。
 */
const EXPAND_UNTIL = 12

const groups = computed<ArticleGroup[]>(() => {
  const byArticle = new Map<number, ArticleGroup>()

  for (const hit of results.value?.articles ?? []) {
    const group = byArticle.get(hit.article)
    if (group) {
      group.hits.push(hit)
      continue
    }

    byArticle.set(hit.article, {
      article: hit.article,
      title: hit.articleTitle,
      hits: [hit],
      open: false,
    })
  }

  // 後端已經照篇號與原文順序排好了，這裡照插入順序走就對
  let shown = 0

  return [...byArticle.values()].map((group) => {
    const open = shown < EXPAND_UNTIL
    if (open) shown += group.hits.length
    return { ...group, open }
  })
})

/** 使用者手動開闔過的篇，覆蓋上面算出來的預設。 */
const toggled = ref<Record<number, boolean>>({})

// 換一個查詢就把手動的開闔忘掉，不然上一次開的那幾篇會跟著新結果亂開
watch(asked, () => {
  toggled.value = {}
})

const isOpen = (group: ArticleGroup) => toggled.value[group.article] ?? group.open

const toggle = (group: ArticleGroup) => {
  toggled.value = { ...toggled.value, [group.article]: !isOpen(group) }
}

/** 查詢字要跟著連結走，落地的那一頁才標得出來、捲得過去。 */
const carry = () => (asked.value ? { q: asked.value } : {})

const toArticle = (article: number) => ({
  name: 'article' as const,
  params: { number: article },
  query: carry(),
})

/**
 * 連去整理過的那三頁時，#名字 指名是哪一筆，落地的那一頁才捲得到它那一格。
 *
 * 光帶 ?q= 不夠：那一頁只會捲到第一個命中處。查「大黃狗」時配裝表有好幾件的說明寫著牠，
 * 點銅鈴鐺卻落在排在前面的另一件上——看起來就是沒跳過去。
 */
const toWuxue = (id: string) => ({ name: 'wuxue' as const, query: carry(), hash: `#${id}` })
const toCompanions = (id: string) => ({ name: 'companions' as const, query: carry(), hash: `#${id}` })
const toLoadout = (id: string) => ({ name: 'loadout' as const, query: carry(), hash: `#${id}` })

/**
 * 稱號跟身份併成一行。查「鬼手」命中的是朱謙——名字裡沒有那兩個字，
 * 不把「江南鬼手」擺出來，看的人不知道為什麼是他。
 */
const whoIs = (row: CompanionRow) =>
  [row.entry.title, row.entry.identity].filter(Boolean).join('・')
</script>

<template>
  <section>
    <header class="page-head">
      <h1>搜尋</h1>
      <p class="lede">
        22 篇原文全文，加上武學圖鑑、隊友名冊與整份配裝表。中文沒有詞邊界，所以是逐字比對——
        打「鬼手」找得到「江南鬼手朱謙」，但打「朱謙」找不到只寫「鬼手」的段落。
      </p>
    </header>

    <!-- 打字就搜（debounce 250ms），「搜尋」鈕只是給按 Enter 之外的人一個著力點 -->
    <form class="search-bar" role="search" @submit.prevent>
      <span class="search-glyph" aria-hidden="true">⌕</span>
      <input
        v-model="typed"
        class="search-input"
        type="search"
        autofocus
        aria-label="關鍵字"
        placeholder="妙手空空、道德、鬼手…"
      />
      <button type="submit" class="search-go">搜尋</button>
    </form>

    <p v-if="!asked" class="status">打幾個字看看。原文、武學、隊友與配裝會一起搜。</p>

    <p v-else-if="pending" class="status">搜尋中…</p>

    <p v-else-if="error" class="status status-error">搜不動：{{ error }}</p>

    <template v-else-if="results">
      <p v-if="total === 0" class="status">
        全站找不到「{{ asked }}」——22 篇原文、武學圖鑑、隊友名冊與整份配裝表都掃過了。
      </p>

      <template v-else>
        <p class="coverage">「{{ asked }}」命中 {{ total }} 處。</p>

        <!--
          三袋整理過的答案排在原文上面，原文是對照組。順序跟首頁的卡一樣是武學、隊友、配裝：
          「那是什麼、那是誰」（幾星、去哪學；在哪條線、怎麼招）是先問的，「要不要帶」是後問的。
        -->
        <section v-if="results.wuxue.length" class="panel">
          <h2>武學（{{ results.wuxue.length }}）</h2>

          <ul class="hit-list">
            <li v-for="row in results.wuxue" :key="row.entry.id" class="hit hit-kit">
              <p class="kit-head">
                <RouterLink class="kit-name" :to="toWuxue(row.entry.id)">{{ row.entry.id }}</RouterLink>
                <span class="tag tag-req">{{ row.entry.category }}</span>
                <span v-if="row.entry.stars" class="tag">★{{ row.entry.stars }}</span>
                <span v-if="row.recommended" class="tag tag-good">攻略推薦</span>
                <span v-if="!row.entry.implemented" class="tag">未實裝</span>
              </p>
              <p v-if="row.entry.trait" class="kit-trait">{{ row.entry.trait }}</p>
              <!-- 一張卡只放一行正文，放「去哪學」——會來搜武學名的人問的就是這個 -->
              <p v-if="row.entry.source" class="kit-advice">{{ row.entry.source }}</p>
            </li>
          </ul>
        </section>

        <section v-if="results.companions.length" class="panel">
          <h2>隊友（{{ results.companions.length }}）</h2>

          <ul class="hit-list">
            <li v-for="row in results.companions" :key="row.entry.id" class="hit hit-kit">
              <p class="kit-head">
                <RouterLink class="kit-name" :to="toCompanions(row.entry.id)">{{
                  row.entry.id
                }}</RouterLink>
                <span v-for="known in row.entry.routes" :key="known" class="tag tag-route">
                  {{ known }}
                </span>
                <span v-if="row.recommend" class="tag tag-good">攻略推薦</span>
                <span v-if="!row.entry.recruitable" class="tag">無法入隊</span>
              </p>
              <p v-if="whoIs(row)" class="kit-trait">{{ whoIs(row) }}</p>
              <!-- 正文放【入隊】：會來搜人名的人問的是「在哪招、怎麼招」 -->
              <p class="kit-advice">{{ row.entry.join }}</p>
            </li>
          </ul>
        </section>

        <section v-if="results.loadout.length" class="panel">
          <h2>配裝（{{ results.loadout.length }}）</h2>

          <!-- 命中的是配裝表裡的東西，就長成配裝表裡那張暖卡：同一件東西不要有兩種樣子 -->
          <ul class="hit-list">
            <li v-for="entry in results.loadout" :key="entry.item.id" class="hit hit-kit">
              <p class="kit-head">
                <RouterLink class="kit-name" :to="toLoadout(entry.item.id)">{{
                  entry.item.id
                }}</RouterLink>
                <span class="tag tag-req">{{ entry.item.category }}</span>
                <span v-if="entry.item.endgame" class="tag tag-good">帶到最後</span>
              </p>
              <p v-if="entry.item.trait" class="kit-trait">{{ entry.item.trait }}</p>
              <p class="kit-advice">{{ entry.item.advice }}</p>
            </li>
          </ul>
        </section>

        <h2 v-if="groups.length" class="results-head">原文（{{ results.articles.length }}）</h2>

        <CollapsibleSection
          v-for="group in groups"
          :key="group.article"
          :title="`第 ${group.article} 篇 ${group.title}`"
          :count="group.hits.length"
          :open="isOpen(group)"
          @toggle="toggle(group)"
        >
          <ul class="hit-list">
            <!--
              段落全文照登，不截字。原文一段本來就二三十字，而且「鬼手 vs 鬼面書生」
              這種同名的東西只有看完整段才分得出來。
            -->
            <li v-for="(hit, index) in group.hits" :key="index" class="hit">
              <p v-if="hit.location" class="hit-where">~{{ hit.location }}</p>
              <p class="hit-text">{{ hit.text }}</p>
            </li>
          </ul>

          <p class="hit-more">
            <RouterLink :to="toArticle(group.article)">在原文裡看這一篇 →</RouterLink>
          </p>
        </CollapsibleSection>
      </template>
    </template>
  </section>
</template>
