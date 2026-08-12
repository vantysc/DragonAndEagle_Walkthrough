import { createPinia, setActivePinia } from 'pinia'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { ArticleSummary } from '@/api/articles'
import { useArticlesStore } from './articles'

const summaries: ArticleSummary[] = [
  { number: 0, title: '序章', sourceUrl: null, bilibiliUrl: null, imageCount: 3 },
  { number: 1, title: '荊襄地區全劇情', sourceUrl: null, bilibiliUrl: null, imageCount: 68 },
  { number: 2, title: '三主城', sourceUrl: null, bilibiliUrl: null, imageCount: 40 },
]

const fetchMock = vi.fn()

beforeEach(() => {
  setActivePinia(createPinia())
  fetchMock.mockReset()
  fetchMock.mockResolvedValue({ ok: true, json: async () => summaries })
  vi.stubGlobal('fetch', fetchMock)
})

afterEach(() => vi.unstubAllGlobals())

describe('目錄', () => {
  it('讀得回 22 篇的摘要', async () => {
    const store = useArticlesStore()

    await store.load()

    expect(store.summaries).toEqual(summaries)
    expect(store.error).toBeUndefined()
  })

  it('兩個頁面都要目錄，但只打一次 API', async () => {
    const store = useArticlesStore()

    await Promise.all([store.load(), store.load()])
    await store.load()

    expect(fetchMock).toHaveBeenCalledOnce()
  })

  it('算得出上一篇與下一篇', async () => {
    const store = useArticlesStore()
    await store.load()

    const { previous, next } = store.neighbours(1)

    expect(previous?.number).toBe(0)
    expect(next?.number).toBe(2)
  })

  it('頭尾兩篇各少一邊', async () => {
    const store = useArticlesStore()
    await store.load()

    expect(store.neighbours(0).previous).toBeUndefined()
    expect(store.neighbours(2).next).toBeUndefined()
  })

  it('清單還沒到位時不會算錯鄰居', () => {
    const store = useArticlesStore()

    expect(store.neighbours(1)).toEqual({ previous: undefined, next: undefined })
  })

  it('抓失敗會記下原因，而且下次還能重試', async () => {
    fetchMock.mockResolvedValueOnce({ ok: false, status: 503 })
    const store = useArticlesStore()

    await store.load()
    expect(store.error).toContain('503')

    await store.load()
    expect(store.error).toBeUndefined()
    expect(store.summaries).toEqual(summaries)
  })
})
