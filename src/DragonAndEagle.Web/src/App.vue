<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { RouterLink, RouterView, useRoute } from 'vue-router'

const route = useRoute()

/** 首頁的頁首坐在水墨 hero 上面，跟它同一塊深墨；其他頁是淺色的紙。 */
const onHome = computed(() => route.name === 'home')

/**
 * 一頁一墨：每個分頁借一支墨當自己的顏色，class 掛上去之後整棵子樹的 --page-ink
 * 與 --accent 就跟著換（規則在 style.css 的 .page-* ）。
 *
 * 要綁三個地方——頁首、主內容、底部導覽。template 是四個並列的根節點、沒有共同的
 * wrapper，只綁在 <main> 上的話頁首那條 2px 墨線取不到值（它是 main 的前一個兄弟，
 * 自訂屬性只往下繼承）。為了一個變數包一層 div 不值得，綁三次比較誠實。
 */
const pageInk = computed(() => {
  switch (route.name) {
    case 'articles':
    case 'article':
      return 'page-guide'
    case 'plan':
      return 'page-plan'
    case 'wuxue':
      return 'page-wuxue'
    case 'companions':
      return 'page-companions'
    case 'loadout':
      return 'page-loadout'
    case 'search':
      return 'page-search'
    default:
      return ''
  }
})

const drawerOpen = ref(false)

// 換頁就把抽屜收起來，不然點完連結它還開著蓋住新的一頁
watch(() => route.fullPath, () => (drawerOpen.value = false))
</script>

<template>
  <header class="site-head" :class="[pageInk, { 'site-head-ink': onHome }]">
    <nav class="brand">
      <RouterLink class="brand-name" :to="{ name: 'home' }">
        蒼龍與白鳥<span class="brand-sub">極限收集</span>
      </RouterLink>

      <!-- 名稱與順序跟首頁那六張卡一致，同一個東西不要有兩種叫法 -->
      <span class="nav-links">
        <RouterLink :to="{ name: 'articles' }">遊戲攻略</RouterLink>
        <RouterLink :to="{ name: 'plan' }">進度追蹤</RouterLink>
        <RouterLink :to="{ name: 'wuxue' }">武學列表</RouterLink>
        <RouterLink :to="{ name: 'companions' }">隊友列表</RouterLink>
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
        <!-- 收起時是三條各借一支墨的橫槓，展開時換成一個叉——狀態靠 aria-expanded 講，這裡只負責看得懂 -->
        <template v-if="drawerOpen">✕</template>
        <span v-else class="nav-toggle-bars" aria-hidden="true">
          <span />
          <span />
          <span />
        </span>
      </button>
    </nav>

    <nav v-if="drawerOpen" class="drawer">
      <RouterLink :to="{ name: 'articles' }">遊戲攻略</RouterLink>
      <RouterLink :to="{ name: 'plan' }">進度追蹤</RouterLink>
      <RouterLink :to="{ name: 'wuxue' }">武學列表</RouterLink>
      <RouterLink :to="{ name: 'companions' }">隊友列表</RouterLink>
      <RouterLink :to="{ name: 'loadout' }">配裝表</RouterLink>
      <RouterLink :to="{ name: 'search' }">網站搜尋</RouterLink>
    </nav>
  </header>

  <main :class="pageInk">
    <RouterView />
  </main>

  <footer class="site-foot">
    <p>攻略原文著作權屬原作者，此處只做繁體轉寫與存檔。</p>
  </footer>

  <!--
    手機上一隻手構得到的地方：六格常用去處。
    參照檔說六格是底部導覽的上限，這剛好踩線——隊友進來時是搜尋讓位，收進頁首的漢堡
    選單；再多一項就得改成「更多」。
  -->
  <nav class="tab-bar" :class="pageInk" aria-label="主要導覽">
    <!-- 「/」是所有網址的前綴，不特別處理的話這一格會永遠亮著 -->
    <RouterLink class="tab-home" :to="{ name: 'home' }">
      <svg viewBox="0 0 24 24" aria-hidden="true">
        <path d="M4 10.5 12 4l8 6.5V20H4z" />
      </svg>
      首頁
    </RouterLink>
    <RouterLink class="tab-guide" :to="{ name: 'articles' }">
      <svg viewBox="0 0 24 24" aria-hidden="true">
        <path d="M5 4h9a3 3 0 0 1 3 3v13H8a3 3 0 0 1-3-3z" />
        <path d="M9 8h5M9 12h5" />
      </svg>
      攻略
    </RouterLink>
    <RouterLink class="tab-plan" :to="{ name: 'plan' }">
      <svg viewBox="0 0 24 24" aria-hidden="true">
        <path d="M5 5h14v14H5z" />
        <path d="m9 12 2 2 4-4" />
      </svg>
      進度
    </RouterLink>
    <RouterLink class="tab-wuxue" :to="{ name: 'wuxue' }">
      <svg viewBox="0 0 24 24" aria-hidden="true">
        <path d="M14.5 17.5 3 6V3h3l11.5 11.5" />
        <path d="m13 19 6-6" />
        <path d="m16 16 4 4" />
      </svg>
      武學
    </RouterLink>
    <RouterLink class="tab-companions" :to="{ name: 'companions' }">
      <svg viewBox="0 0 24 24" aria-hidden="true">
        <circle cx="12" cy="8" r="3.5" />
        <path d="M5 20c0-3.9 3.1-6.5 7-6.5s7 2.6 7 6.5" />
      </svg>
      隊友
    </RouterLink>
    <RouterLink class="tab-loadout" :to="{ name: 'loadout' }">
      <svg viewBox="0 0 24 24" aria-hidden="true">
        <path d="M12 4l7 3v5c0 4-3 6.5-7 8-4-1.5-7-4-7-8V7z" />
      </svg>
      配裝
    </RouterLink>
  </nav>
</template>
