import { flushPromises, mount } from '@vue/test-utils'
import { createPinia } from 'pinia'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { createMemoryHistory, createRouter } from 'vue-router'
import type { Article, ArticleSummary } from '@/api/articles'
import { routes } from '@/router'
import ArticleView from './ArticleView.vue'

const summaries: ArticleSummary[] = [
  { number: 0, title: '序章', sourceUrl: null, bilibiliUrl: null, imageCount: 3 },
  { number: 1, title: '荊襄地區全劇情', sourceUrl: null, bilibiliUrl: null, imageCount: 68 },
  { number: 2, title: '三主城', sourceUrl: null, bilibiliUrl: null, imageCount: 40 },
]

const article: Article = {
  ...summaries[1],
  sourceUrl: 'https://zhuanlan.zhihu.com/p/3074159915',
  body: '上來先過劇情\n\n~襄陽城\n\n進城找官兵\n\n![Image 1](img/01/001.jpg)',
}

const fetchMock = vi.fn()

async function render(number = '1', query = '') {
  const router = createRouter({ history: createMemoryHistory(), routes })
  await router.push(`/articles/${number}${query}`)
  await router.isReady()

  const wrapper = mount(ArticleView, {
    props: { number },
    global: { plugins: [router, createPinia()] },
  })
  await flushPromises()

  return wrapper
}

beforeEach(() => {
  fetchMock.mockReset()
  fetchMock.mockImplementation(async (path: string) =>
    path === '/api/articles'
      ? { ok: true, json: async () => summaries }
      : { ok: true, json: async () => article },
  )
  vi.stubGlobal('fetch', fetchMock)
})

afterEach(() => vi.unstubAllGlobals())

describe('原文頁', () => {
  it('渲染正文，圖片指到得到的位址', async () => {
    const wrapper = await render()

    expect(wrapper.text()).toContain('上來先過劇情')

    const image = wrapper.find('.prose img')
    expect(image.attributes('src')).toBe('/img/01/001.jpg')
    expect(image.attributes('loading')).toBe('lazy')
  })

  it('列出地點，錨點對得上正文的標題', async () => {
    const wrapper = await render()

    const anchor = wrapper.find('.toc a')
    expect(anchor.text()).toBe('襄陽城')
    expect(anchor.attributes('href')).toBe('#loc-0')
    expect(wrapper.find('.prose h2').attributes('id')).toBe('loc-0')
  })

  it('帶得出知乎原文的連結', async () => {
    const wrapper = await render()

    expect(wrapper.find('.sources a').attributes('href')).toBe(article.sourceUrl)
  })

  it('接得上上一篇與下一篇', async () => {
    const wrapper = await render()

    const links = wrapper.findAll('.pager a')
    expect(links.map((l) => l.attributes('href'))).toEqual(['/articles/0', '/articles/2'])
  })

  it('從搜尋帶著關鍵字進來會標出命中', async () => {
    const wrapper = await render('1', '?q=官兵')

    const marks = wrapper.findAll('.prose mark.hit')
    expect(marks).toHaveLength(1)
    expect(marks[0].text()).toBe('官兵')
  })

  it('沒帶關鍵字就一個 mark 都不加', async () => {
    const wrapper = await render()

    expect(wrapper.findAll('.prose mark')).toHaveLength(0)
  })

  it('讀不到那篇就說是哪一篇讀不到', async () => {
    fetchMock.mockImplementation(async (path: string) =>
      path === '/api/articles'
        ? { ok: true, json: async () => summaries }
        : { ok: false, status: 404 },
    )

    const wrapper = await render()

    expect(wrapper.find('.status-error').text()).toContain('第 1 篇')
    expect(wrapper.find('.prose').exists()).toBe(false)
  })
})
