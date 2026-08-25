<script setup lang="ts">
import { RouterLink } from 'vue-router'

/**
 * 四個入口，各自一句話說明它幫得上什麼忙。
 *
 * 排序照「拿到手之後會用到的先後」：第一次來的人先讀攻略，開始玩了才需要進度追蹤，
 * 配裝表是玩到後面在對的，搜尋是想起某個名詞時才用。
 */
const entries = [
  {
    to: { name: 'articles' } as const,
    title: '遊戲攻略',
    hint: '知乎「極限收集攻略」全 22 篇，原文與截圖一併存檔。',
  },
  {
    to: { name: 'plan' } as const,
    title: '進度追蹤',
    hint: '填目前的進度與屬性，只列出接下來真的做得到、又不能錯過的事。',
  },
  {
    to: { name: 'loadout' } as const,
    title: '配裝表',
    hint: '這週目最後該帶的心法、招式、裝備與特性，可依路線篩。',
  },
  {
    to: { name: 'search' } as const,
    title: '網站搜尋',
    hint: '22 篇原文與整份配裝表逐字比對，找得到就直接標給你看。',
  },
]
</script>

<template>
  <section>
    <header class="page-head">
      <h1>蒼龍與白鳥・極限收集</h1>
      <p class="lede">
        照著這份攻略打一輪全收集要記的事太多，所以把它拆成四塊：原文擺著隨時翻，
        待辦讓站幫你算，配裝表和搜尋負責回答「那個東西在哪」。
      </p>
    </header>

    <ul class="home-list">
      <li v-for="entry in entries" :key="entry.title">
        <RouterLink class="home-card" :to="entry.to">
          <span class="home-title">{{ entry.title }}</span>
          <span class="home-hint">{{ entry.hint }}</span>
        </RouterLink>
      </li>
    </ul>
  </section>
</template>
