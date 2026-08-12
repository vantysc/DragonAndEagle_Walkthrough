<script setup lang="ts">
import { onMounted } from 'vue'
import { RouterLink } from 'vue-router'
import { useArticlesStore } from '@/stores/articles'

const articles = useArticlesStore()

onMounted(() => articles.load())
</script>

<template>
  <section>
    <header class="page-head">
      <h1>繁體原文</h1>
      <p class="lede">
        知乎「極限收集攻略」全 22 篇，原文與截圖一併存檔，來源哪天收掉也還看得到。
      </p>
    </header>

    <p v-if="articles.pending" class="status">讀取中…</p>

    <p v-else-if="articles.error" class="status status-error">
      讀不到原文清單：{{ articles.error }}
    </p>

    <ol v-else class="article-list">
      <li v-for="article in articles.summaries" :key="article.number">
        <RouterLink
          class="article-card"
          :to="{ name: 'article', params: { number: article.number } }"
        >
          <span class="article-no">{{ String(article.number).padStart(2, '0') }}</span>
          <span class="article-title">{{ article.title }}</span>
          <span class="article-meta">{{ article.imageCount }} 張圖</span>
        </RouterLink>
      </li>
    </ol>
  </section>
</template>
