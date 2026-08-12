import { ref, shallowRef, watchEffect, type Ref, type ShallowRef } from 'vue'

export interface AsyncResult<T> {
  data: ShallowRef<T | undefined>
  error: Ref<string | undefined>
  pending: Ref<boolean>
}

/**
 * 跑一個非同步取值，並把載入中／失敗攤成畫面直接綁得上的狀態。
 *
 * 用 `watchEffect` 是為了讓「換一篇就重抓」自動成立：`load` 裡讀到的響應式來源
 * （例如路由參數）會被追蹤。追蹤只在第一個 await 之前有效，所以 `load` 必須先同步
 * 讀完參數再發請求。
 */
export function useAsync<T>(load: () => Promise<T>): AsyncResult<T> {
  const data = shallowRef<T | undefined>()
  const error = ref<string | undefined>()
  const pending = ref(true)

  // 連點上一篇下一篇時，先發的請求可能後回來。只認最後一次的結果。
  let latest = 0

  watchEffect(async () => {
    const ticket = ++latest
    pending.value = true
    error.value = undefined

    try {
      const result = await load()
      if (ticket !== latest) return
      data.value = result
    } catch (e) {
      if (ticket !== latest) return
      error.value = e instanceof Error ? e.message : String(e)
      data.value = undefined
    } finally {
      if (ticket === latest) pending.value = false
    }
  })

  return { data, error, pending }
}
