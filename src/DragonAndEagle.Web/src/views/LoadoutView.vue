<script setup lang="ts">
import { computed, ref } from 'vue'
import { RouterLink } from 'vue-router'
import { fetchLoadout, fetchVocabulary, type LoadoutCategory } from '@/api/plan'
import { useAsync } from '@/lib/useAsync'

const { data: rows, error, pending } = useAsync(fetchLoadout)
const { data: vocabulary } = useAsync(fetchVocabulary)

const knownRoutes = computed(() => vocabulary.value?.routes ?? [])

/** 空字串是「不分路線，全部列出來」。 */
const route = ref('')

// 使用者要的是「這週目最後該帶什麼」，所以預設就是終局那一份；過渡期的東西要自己打開
const endgameOnly = ref(true)

const shown = computed(() =>
  (rows.value ?? []).filter(
    ({ item }) =>
      (!endgameOnly.value || item.endgame) &&
      // 通用的東西不管選哪條線都要留著
      (route.value === '' || item.routes.length === 0 || item.routes.includes(route.value)),
  ),
)

/** 固定順序：先講學什麼（根基在前），再講穿什麼，最後是特性與吃的。 */
const CATEGORIES: LoadoutCategory[] = ['心法', '武功', '裝備', '特性', '食譜']

const groups = computed(() =>
  CATEGORIES.map((category) => ({
    category,
    items: shown.value.filter((e) => e.item.category === category),
  })).filter((group) => group.items.length > 0),
)

/**
 * 有東西、但被目前的條件整類篩光的類別。
 *
 * 沉默的空白會被讀成「這一類沒有推薦」。實際上多半是還沒謄寫到：終局的特性要看
 * 第 15 篇之後那幾條路線，前五篇拿得到的六個特性都是過渡或啟用用的。
 */
const emptied = computed(() => {
  const left = new Set(shown.value.map((e) => e.item.category))
  const had = new Set((rows.value ?? []).map((e) => e.item.category))

  return CATEGORIES.filter((category) => had.has(category) && !left.has(category))
})
</script>

<template>
  <section>
    <header class="page-head">
      <h1>配裝表</h1>
      <p class="lede">
        攻略推薦的心法、招式、裝備與特性，連同它帶什麼特性、什麼時候才用得上。要照你目前
        的進度看該先處理哪幾件，到<RouterLink :to="{ name: 'plan' }">進度追蹤</RouterLink>。
      </p>
    </header>

    <!--
      半滿的表最容易被當成完整答案。寧可先說清楚缺什麼，也不要讓人照著這張表配到一半
      才發現後面沒了。
    -->
    <p class="coverage">
      目前只涵蓋到第 5 篇（江南篇前半）。第 6–21 篇還沒謄寫，中原篇之後的畢業裝備、
      以及第 15 篇之後那幾條互斥路線的專屬配置都還沒進來——這裡看到的是一半。
    </p>

    <div class="panel">
      <div class="field">
        <span class="field-label">路線</span>
        <label class="choice-chip">
          <input v-model="route" type="radio" value="" />
          不分路線
        </label>
        <label v-for="known in knownRoutes" :key="known" class="choice-chip">
          <input v-model="route" type="radio" :value="known" />
          {{ known }}
        </label>
        <p class="hint">選了之後只留通用的，加上那條線專屬的。</p>
      </div>

      <label class="choice-chip">
        <input v-model="endgameOnly" type="checkbox" />
        只看終局配置
      </label>
      <p class="hint">關掉會連過渡期用的東西（大夏劍、桃木劍那些）一起列出來。</p>
    </div>

    <p v-if="pending" class="status">讀取中…</p>

    <p v-else-if="error" class="status status-error">讀不到配裝表：{{ error }}</p>

    <template v-else>
      <p v-if="!groups.length" class="status">
        這個條件下還沒有東西——已謄寫的五篇裡沒有這條路線專屬的配裝。
      </p>

      <p v-else-if="emptied.length" class="coverage">
        目前的條件下一件{{ emptied.join('、') }}都沒有。前五篇裡是有的，只是全被上面那兩個
        條件篩掉了——把篩選放寬就看得到。
      </p>

      <section v-for="group in groups" :key="group.category" class="panel">
        <h2>{{ group.category }}（{{ group.items.length }}）</h2>

        <ul class="kit-list">
          <li v-for="entry in group.items" :key="entry.item.id" class="kit">
            <p class="kit-head">
              <span class="kit-name">{{ entry.item.id }}</span>
              <span v-if="entry.item.endgame" class="tag tag-good">帶到最後</span>
              <span v-for="known in entry.item.routes" :key="known" class="tag tag-route">
                {{ known }}
              </span>
              <span v-for="need in entry.item.requires" :key="need" class="tag">{{ need }}</span>
            </p>

            <p v-if="entry.item.trait" class="kit-trait">{{ entry.item.trait }}</p>

            <p class="kit-advice">{{ entry.item.advice }}</p>

            <p class="kit-from">
              出自「{{ entry.sourceTitle }}」・
              <RouterLink :to="{ name: 'article', params: { number: entry.sourceArticle } }">
                第 {{ entry.sourceArticle }} 篇
              </RouterLink>
            </p>
          </li>
        </ul>
      </section>
    </template>
  </section>
</template>
