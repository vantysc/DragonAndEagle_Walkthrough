<script setup lang="ts">
import { computed } from 'vue'
import { segment } from '@/lib/highlight'

/**
 * 一段文字，命中的部分包成 `<mark class="hit">`。
 *
 * 用在 Vue 自己畫的清單上（配裝表）。原文頁走的是另一條路：那邊是 `v-html` 出來的
 * 一大塊，直接動 DOM 比較省事，見 `lib/highlight.ts` 的 `highlight`。
 */
const props = defineProps<{ text: string; query: string }>()

const parts = computed(() => segment(props.text, props.query))
</script>

<template>
  <template v-for="(part, index) in parts" :key="index"
    ><mark v-if="part.hit" class="hit">{{ part.text }}</mark
    ><template v-else>{{ part.text }}</template></template
  >
</template>
