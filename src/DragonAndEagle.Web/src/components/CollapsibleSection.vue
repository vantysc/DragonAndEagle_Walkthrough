<script setup lang="ts">
defineProps<{
  title: string
  count: number
  open: boolean
  /** 展開後先講一句這一段是什麼。收合時不佔位置。 */
  hint?: string
}>()

defineEmits<{ toggle: [] }>()
</script>

<template>
  <!--
    沒有用 <details>：收起來的時候裡面要真的不渲染。整份攻略近三百件事，全部掛在 DOM
    上手機會頓——而「一次看到太多」正是這一頁本來的毛病，收合就該真的把東西收掉。
  -->
  <section class="section">
    <button type="button" class="section-head" :aria-expanded="open" @click="$emit('toggle')">
      <span class="section-mark" aria-hidden="true">{{ open ? '▾' : '▸' }}</span>
      <span class="section-title">{{ title }}</span>
      <span class="section-count">{{ count }}</span>
      <span class="section-extra"><slot name="meta" /></span>
    </button>

    <div v-if="open" class="section-body">
      <p v-if="hint" class="hint">{{ hint }}</p>
      <slot />
    </div>
  </section>
</template>
