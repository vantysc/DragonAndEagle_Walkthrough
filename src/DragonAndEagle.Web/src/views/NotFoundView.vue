<script setup lang="ts">
import { RouterLink } from 'vue-router'
</script>

<template>
  <section class="page-head">
    <h1>沒有這一頁</h1>
    <p class="lede">網址可能打錯了，或那篇還沒收進來。</p>
    <p><RouterLink :to="{ name: 'articles' }">回原文目錄</RouterLink></p>
  </section>
</template>
