<script setup lang="ts">
import { computed, onMounted, onUnmounted, ref, watch } from 'vue'
import { RouterLink, useRoute } from 'vue-router'
import { fetchArticle } from '@/api/articles'
import { highlight } from '@/lib/highlight'
import { keepInView } from '@/lib/keepInView'
import { locationsOf, toHtml } from '@/lib/markdown'
import { useAsync } from '@/lib/useAsync'
import { useArticlesStore } from '@/stores/articles'

const props = defineProps<{ number: string }>()

const store = useArticlesStore()
onMounted(() => store.load())

// 路由參數一定是字串，這裡收斂成數字，下面就不用一直轉
const current = computed(() => Number(props.number))

const { data: article, error, pending } = useAsync(() => fetchArticle(current.value))

const html = computed(() => (article.value ? toHtml(article.value.body) : ''))
const locations = computed(() => (article.value ? locationsOf(article.value.body) : []))
const neighbours = computed(() => store.neighbours(current.value))

const route = useRoute()
const prose = ref<HTMLElement | null>(null)

/** 上一次的重捲還在跑的話要先收掉，換一篇就不該再管上一篇的位置。 */
let stopScrolling = () => {}

/**
 * 正文一畫出來就標記命中並捲過去。
 *
 * 順帶修掉一個既有的問題：正文是非同步載入的，冷開 `/articles/7#loc-3` 時 router 的
 * `scrollBehavior` 早在正文存在之前就跑完了，錨點只有站內熱跳轉才有效。這裡補上。
 */
watch(
  [html, prose],
  () => {
    stopScrolling()

    const el = prose.value
    if (!el || !html.value) return

    const hit = highlight(el, String(route.query.q ?? ''))

    const target = hit ?? (route.hash ? document.querySelector(route.hash) : null)
    if (!target) return

    // 圖是延後載入的，會在捲完之後才把內容往下推——捲一次不夠，見 keepInView
    stopScrolling = keepInView(target, el)
  },
  { flush: 'post' },
)

onUnmounted(() => stopScrolling())
</script>

<template>
  <article>
    <p v-if="pending" class="status">讀取中…</p>

    <p v-else-if="error" class="status status-error">讀不到第 {{ current }} 篇：{{ error }}</p>

    <template v-else-if="article">
      <div class="article-grid">
        <!-- 桌機把地點釘在左邊跟著正文走；窄螢幕改用紙裡那排膠囊 -->
        <nav v-if="locations.length" class="side-toc" aria-label="地點">
          <p class="side-toc-label">本篇地點</p>

          <!-- 標的是「跳到哪」而不是「捲到哪」，所以看 route.hash 就夠，不引 scroll-spy -->
          <a
            v-for="location in locations"
            :key="location.id"
            :href="`#${location.id}`"
            :class="{ 'is-current': route.hash === `#${location.id}` }"
          >
            {{ location.text }}
          </a>
        </nav>

        <!-- 篇號、標題、來源與正文同在一張紙上：它們是同一篇文章，不該被紙的邊界切開 -->
        <div class="paper">
          <header class="page-head">
            <p class="eyebrow">第 {{ current }} 篇</p>
            <h1>{{ article.title }}</h1>
            <p class="sources">
              <a v-if="article.sourceUrl" :href="article.sourceUrl" rel="noreferrer" target="_blank">
                知乎原文
              </a>
              <a
                v-if="article.bilibiliUrl"
                :href="article.bilibiliUrl"
                rel="noreferrer"
                target="_blank"
              >
                B 站
              </a>
              <span>{{ article.imageCount }} 張圖</span>
            </p>
          </header>

          <nav v-if="locations.length" class="toc" aria-label="地點">
            <span class="toc-label">跳到</span>
            <a v-for="location in locations" :key="location.id" :href="`#${location.id}`">
              {{ location.text }}
            </a>
          </nav>

          <!--
            原文是自己抓下來存檔的純 markdown，裡面一個 HTML 標記都沒有（API 那邊有測試守著），
            所以這裡直接 v-html，不再多掛一層淨化。哪天原文來源換了，那個測試會先紅。
          -->
          <div ref="prose" class="prose" v-html="html" />
        </div>
      </div>
    </template>

    <nav class="pager">
      <RouterLink
        v-if="neighbours.previous"
        :to="{ name: 'article', params: { number: neighbours.previous.number } }"
      >
        ← {{ neighbours.previous.title }}
      </RouterLink>
      <span v-else />

      <RouterLink
        v-if="neighbours.next"
        :to="{ name: 'article', params: { number: neighbours.next.number } }"
      >
        {{ neighbours.next.title }} →
      </RouterLink>
    </nav>
  </article>
</template>
