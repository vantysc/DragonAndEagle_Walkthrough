<script setup lang="ts">
import { RouterLink, RouterView } from 'vue-router'
</script>

<template>
  <header class="site-head">
    <nav class="brand">
      <RouterLink class="brand-name" :to="{ name: 'home' }">
        蒼龍與白鳥<span class="brand-sub">極限收集</span>
      </RouterLink>
      <RouterLink :to="{ name: 'articles' }">攻略</RouterLink>
      <RouterLink :to="{ name: 'plan' }">進度追蹤</RouterLink>
      <RouterLink :to="{ name: 'loadout' }">配裝表</RouterLink>
      <RouterLink :to="{ name: 'search' }">搜尋</RouterLink>
    </nav>
  </header>

  <main>
    <RouterView />
  </main>

  <footer class="site-foot">
    <p>攻略原文著作權屬原作者，此處只做繁體轉寫與存檔。</p>
  </footer>
</template>
