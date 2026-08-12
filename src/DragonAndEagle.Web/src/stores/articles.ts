import { defineStore } from 'pinia'
import { ref } from 'vue'
import { fetchArticles, type ArticleSummary } from '@/api/articles'

/**
 * 22 篇的目錄。清單頁要它列出來，原文頁要它算上一篇／下一篇，
 * 內容又從頭到尾不會變，所以抓一次就留著。
 */
export const useArticlesStore = defineStore('articles', () => {
  const summaries = ref<ArticleSummary[]>([])
  const error = ref<string | undefined>()
  const pending = ref(false)

  let inflight: Promise<void> | undefined

  async function run(): Promise<void> {
    pending.value = true
    error.value = undefined

    try {
      summaries.value = await fetchArticles()
    } catch (e) {
      error.value = e instanceof Error ? e.message : String(e)
      // 失敗就把快取丟掉，下次進頁面還能重試
      inflight = undefined
    } finally {
      pending.value = false
    }
  }

  function load(): Promise<void> {
    inflight ??= run()
    return inflight
  }

  /** 上一篇／下一篇。清單還沒到位時兩邊都是 undefined，頁面自己會把按鈕收起來。 */
  function neighbours(number: number) {
    const at = summaries.value.findIndex((a) => a.number === number)

    return {
      previous: at > 0 ? summaries.value[at - 1] : undefined,
      next: at >= 0 ? summaries.value[at + 1] : undefined,
    }
  }

  return { summaries, error, pending, load, neighbours }
})
