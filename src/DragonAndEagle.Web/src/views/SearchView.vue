<script setup lang="ts">
import { computed, onUnmounted, ref, watch } from 'vue'
import { RouterLink, useRoute, useRouter } from 'vue-router'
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
  return r ? r.articles.length + r.events.length + r.loadout.length : 0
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

/** 連回原文那一篇，並把查詢字帶過去讓它標出來。 */
const toArticle = (article: number) => ({
  name: 'article' as const,
  params: { number: article },
  query: asked.value ? { q: asked.value } : {},
})
</script>

<template>
  <section>
    <header class="page-head">
      <h1>搜尋</h1>
      <p class="lede">
        22 篇原文全文，加上結構化的事件與配裝。中文沒有詞邊界，所以是逐字比對——
        打「鬼手」找得到「江南鬼手朱謙」，但打「朱謙」找不到只寫「鬼手」的段落。
      </p>
    </header>

    <div class="panel">
      <label class="field">
        <span class="field-label">關鍵字</span>
        <input
          v-model="typed"
          class="search-input"
          type="search"
          autofocus
          placeholder="妙手空空、道德、鬼手…"
        />
      </label>
    </div>

    <p v-if="!asked" class="status">打幾個字看看。攻略、事件、配裝會一起搜。</p>

    <p v-else-if="pending" class="status">搜尋中…</p>

    <p v-else-if="error" class="status status-error">搜不動：{{ error }}</p>

    <template v-else-if="results">
      <p v-if="total === 0" class="status">
        全站找不到「{{ asked }}」——22 篇原文、所有事件與配裝都掃過了。
      </p>

      <template v-else>
        <p class="coverage">「{{ asked }}」命中 {{ total }} 處。</p>

        <!-- 事件與配裝排在原文上面：它們是整理過的答案，原文是對照組 -->
        <section v-if="results.events.length" class="panel">
          <h2>事件（{{ results.events.length }}）</h2>

          <ul class="hit-list">
            <li v-for="event in results.events" :key="event.id" class="hit">
              <p class="hit-head">
                <RouterLink :to="toArticle(event.article)">{{ event.title }}</RouterLink>
                <span class="tag tag-kind">{{ event.kind }}</span>
                <span v-if="event.missable" class="tag tag-danger">錯過就沒了</span>
                <span v-for="known in event.routes" :key="known" class="tag tag-route">
                  {{ known }}
                </span>
              </p>
              <p class="hit-where">第 {{ event.article }} 篇・{{ event.region }} {{ event.location }}</p>
            </li>
          </ul>
        </section>

        <section v-if="results.loadout.length" class="panel">
          <h2>配裝（{{ results.loadout.length }}）</h2>

          <ul class="hit-list">
            <li v-for="entry in results.loadout" :key="entry.item.id" class="hit">
              <p class="hit-head">
                <RouterLink :to="{ name: 'loadout' }">{{ entry.item.id }}</RouterLink>
                <span class="tag">{{ entry.item.category }}</span>
                <span v-if="entry.item.endgame" class="tag tag-good">帶到最後</span>
              </p>
              <p v-if="entry.item.trait" class="hit-where">{{ entry.item.trait }}</p>
              <p class="hit-text">{{ entry.item.advice }}</p>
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
