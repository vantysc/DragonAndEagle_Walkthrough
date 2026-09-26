<script setup lang="ts">
import { RouterLink } from 'vue-router'

/**
 * 主視覺跟那 1,121 張攻略截圖放在同一個地方（API 的 wwwroot/img），不進 public/——
 * 進 public/ 的話每次 build 都會再複製一份到 wwwroot，同一張圖在版控裡存兩次。
 * 開發時 vite 已經把 /img 代理到後端，兩邊都拿得到。
 *
 * 綁成字串而不是寫死 src=""：靜態 src 會被當成待解析的模組，測試裡直接炸。
 */
const heroArt = '/img/hero-v2.webp'

/**
 * ink 是各張卡自己的墨色，對到該卡連過去那一頁的頁面墨——六張卡吃同一個
 * var(--card) 的話，首頁就是六張一模一樣的半透明白卡，整片是平的。
 */
const entries = [
  {
    no: '01',
    to: { name: 'articles' } as const,
    ink: 'card-celadon',
    title: '遊戲攻略',
    hint: '知乎「極限收集攻略」全 22 篇，原文與截圖一併存檔。',
  },
  {
    no: '02',
    to: { name: 'plan' } as const,
    ink: 'card-slate',
    title: '進度追蹤',
    hint: '填目前的進度與屬性，只列出接下來真的做得到、又不能錯過的事。',
  },
  {
    no: '03',
    to: { name: 'wuxue' } as const,
    ink: 'card-indigo',
    title: '武學列表',
    hint: '全 375 部武學的星級、威力與學法，含攻略沒推薦的那些。',
  },
  {
    no: '04',
    to: { name: 'companions' } as const,
    ink: 'card-vermilion',
    title: '隊友列表',
    hint: '全 100 名隊友的入隊方法、特性與武功，含攻略明講好用的那幾位。',
  },
  {
    no: '05',
    to: { name: 'loadout' } as const,
    ink: 'card-ochre',
    title: '配裝表',
    hint: '這週目最後該帶的心法、招式、裝備與特性，可依路線篩。',
  },
  {
    no: '06',
    to: { name: 'search' } as const,
    ink: 'card-wisteria',
    title: '網站搜尋',
    hint: '22 篇原文、武學圖鑑、隊友名冊與整份配裝表逐字比對，找得到就標給你看。',
  },
]
</script>

<template>
  <div>
    <section class="hero">
      <div class="hero-inner">
        <div>
          <!-- 數字對著實際資料寫死：events/*.json 943 筆、loadout.json 312 件、wwwroot/img 1,121 張 -->
          <p class="hero-eyebrow">22 篇圖文攻略・943 件事件・1,121 張截圖</p>
          <!-- 站名在頁首已經有了，這裡放標語，不要再寫一次站名 -->
          <h1 class="hero-title">一輪全收集<br />該記的事，這裡幫你記</h1>
          <p class="hero-lede">
            照著這份攻略打一輪全收集要記的事太多，所以把它拆成六塊：原文擺著隨時翻，
            待辦讓站幫你算，武學、隊友、配裝與搜尋負責回答「在哪、怎麼拿、值不值得」。
          </p>

          <p class="hero-cta">
            <RouterLink class="pill-button" :to="{ name: 'plan' }">開始追蹤進度</RouterLink>
            <RouterLink class="pill-button pill-button-ghost" :to="{ name: 'articles' }">
              翻原文 →
            </RouterLink>
          </p>
        </div>

        <!--
          彩色水墨主視覺已經先分過色（冷墨→青碧→苔→赭→霧白），這裡只負責裱起來——
          不要再另外套 filter 或 mix-blend-mode。
        -->
        <div class="hero-art">
          <img :src="heroArt" alt="蒼龍與白鳥 水墨主視覺" />
        </div>
      </div>
    </section>

    <div class="home-body">
      <div class="home-heading">
        <h2>六個入口</h2>
      </div>

      <ul class="home-list">
        <li v-for="entry in entries" :key="entry.title">
          <RouterLink class="home-card" :class="entry.ink" :to="entry.to">
            <span class="home-no">{{ entry.no }}</span>
            <span class="home-title">{{ entry.title }}</span>
            <span class="home-hint">{{ entry.hint }}</span>
          </RouterLink>
        </li>
      </ul>

      <dl class="home-stats">
        <div>
          <dt>已完成謄寫</dt>
          <dd>22 / 22 篇</dd>
        </div>
        <div>
          <dt>結構化事件</dt>
          <dd>943 件</dd>
        </div>
        <div>
          <dt>可取得物</dt>
          <dd>312 件</dd>
        </div>
        <div>
          <dt>收錄武學</dt>
          <dd>375 部</dd>
        </div>
        <div>
          <dt>收錄隊友</dt>
          <dd>100 名</dd>
        </div>
      </dl>
    </div>
  </div>
</template>
