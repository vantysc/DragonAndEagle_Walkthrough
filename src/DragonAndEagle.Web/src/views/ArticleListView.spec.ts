import { flushPromises, mount } from '@vue/test-utils'
import { createPinia } from 'pinia'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { createMemoryHistory, createRouter } from 'vue-router'
import type { ArticleSummary } from '@/api/articles'
import { routes } from '@/router'
import ArticleListView from './ArticleListView.vue'

const summaries: ArticleSummary[] = [
  { number: 0, title: '序章', sourceUrl: null, bilibiliUrl: null, imageCount: 3 },
  { number: 1, title: '荊襄地區全劇情', sourceUrl: null, bilibiliUrl: null, imageCount: 68 },
]

const fetchMock = vi.fn()

async function render() {
  const router = createRouter({ history: createMemoryHistory(), routes })
  await router.push('/articles')
  await router.isReady()

  const wrapper = mount(ArticleListView, {
    global: { plugins: [router, createPinia()] },
  })
  await flushPromises()

  return wrapper
}

beforeEach(() => {
  fetchMock.mockReset()
  fetchMock.mockResolvedValue({ ok: true, json: async () => summaries })
  vi.stubGlobal('fetch', fetchMock)
})

afterEach(() => vi.unstubAllGlobals())

describe('原文目錄', () => {
  it('每一篇都列出來，而且點得進去', async () => {
    const wrapper = await render()

    const links = wrapper.findAll('a.article-card')
    expect(links).toHaveLength(2)
    expect(links[1].attributes('href')).toBe('/articles/1')
    expect(links[1].text()).toContain('荊襄地區全劇情')
  })

  it('篇號補到兩位數，序章排在最前面', async () => {
    const wrapper = await render()

    expect(wrapper.findAll('.article-no').map((n) => n.text())).toEqual(['00', '01'])
  })

  it('讀不到就說讀不到，不要留白畫面', async () => {
    fetchMock.mockResolvedValue({ ok: false, status: 500 })

    const wrapper = await render()

    expect(wrapper.find('.status-error').text()).toContain('500')
    expect(wrapper.findAll('a.article-card')).toHaveLength(0)
  })
})
