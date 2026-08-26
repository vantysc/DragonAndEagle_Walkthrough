<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { RouterLink, RouterView, useRoute } from 'vue-router'

const route = useRoute()

/** 首頁的頁首坐在水墨 hero 上面，跟它同一塊深墨；其他頁是淺色的紙。 */
const onHome = computed(() => route.name === 'home')

const drawerOpen = ref(false)

// 換頁就把抽屜收起來，不然點完連結它還開著蓋住新的一頁
watch(() => route.fullPath, () => (drawerOpen.value = false))
</script>

<template>
  <header class="site-head" :class="{ 'site-head-ink': onHome }">
    <nav class="brand">
      <RouterLink class="brand-name" :to="{ name: 'home' }">
        蒼龍與白鳥<span class="brand-sub">極限收集</span>
      </RouterLink>

      <!-- 名稱與順序跟首頁那四張卡一致，同一個東西不要有兩種叫法 -->
      <span class="nav-links">
        <RouterLink :to="{ name: 'articles' }">遊戲攻略</RouterLink>
        <RouterLink :to="{ name: 'plan' }">進度追蹤</RouterLink>
        <RouterLink :to="{ name: 'loadout' }">配裝表</RouterLink>
        <RouterLink :to="{ name: 'search' }">網站搜尋</RouterLink>
      </span>

      <button
        type="button"
        class="nav-toggle"
        :aria-expanded="drawerOpen"
        aria-label="選單"
        @click="drawerOpen = !drawerOpen"
      >
        {{ drawerOpen ? '✕' : '☰' }}
      </button>
    </nav>

    <nav v-if="drawerOpen" class="drawer">
      <RouterLink :to="{ name: 'articles' }">遊戲攻略</RouterLink>
      <RouterLink :to="{ name: 'plan' }">進度追蹤</RouterLink>
      <RouterLink :to="{ name: 'loadout' }">配裝表</RouterLink>
      <RouterLink :to="{ name: 'search' }">網站搜尋</RouterLink>
    </nav>
  </header>

  <main>
    <RouterView />
  </main>

  <footer class="site-foot">
    <p>攻略原文著作權屬原作者，此處只做繁體轉寫與存檔。</p>
  </footer>

  <!-- 手機上一隻手構得到的地方：五格常用去處 -->
  <nav class="tab-bar" aria-label="主要導覽">
    <!-- 「/」是所有網址的前綴，不特別處理的話這一格會永遠亮著 -->
    <RouterLink class="tab-home" :to="{ name: 'home' }">
      <svg viewBox="0 0 24 24" aria-hidden="true">
        <path d="M4 10.5 12 4l8 6.5V20H4z" />
      </svg>
      首頁
    </RouterLink>
    <RouterLink :to="{ name: 'articles' }">
      <svg viewBox="0 0 24 24" aria-hidden="true">
        <path d="M5 4h9a3 3 0 0 1 3 3v13H8a3 3 0 0 1-3-3z" />
        <path d="M9 8h5M9 12h5" />
      </svg>
      攻略
    </RouterLink>
    <RouterLink :to="{ name: 'plan' }">
      <svg viewBox="0 0 24 24" aria-hidden="true">
        <path d="M5 5h14v14H5z" />
        <path d="m9 12 2 2 4-4" />
      </svg>
      進度
    </RouterLink>
    <RouterLink :to="{ name: 'loadout' }">
      <svg viewBox="0 0 24 24" aria-hidden="true">
        <path d="M12 4l7 3v5c0 4-3 6.5-7 8-4-1.5-7-4-7-8V7z" />
      </svg>
      配裝
    </RouterLink>
    <RouterLink :to="{ name: 'search' }">
      <svg viewBox="0 0 24 24" aria-hidden="true">
        <circle cx="11" cy="11" r="6" />
        <path d="m16 16 4 4" />
      </svg>
      搜尋
    </RouterLink>
  </nav>
</template>
