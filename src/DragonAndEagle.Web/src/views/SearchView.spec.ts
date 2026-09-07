import { flushPromises, mount } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { createMemoryHistory, createRouter, type Router } from 'vue-router'
import type { SearchResponse } from '@/api/search'
import { routes } from '@/router'
import SearchView from './SearchView.vue'

const results: SearchResponse = {
  query: '鬼手',
  articles: [
    { article: 4, articleTitle: '江南', location: '收江南鬼手朱謙', text: '去王公廟觸發鬼手劇情' },
    { article: 4, articleTitle: '江南', location: '收江南鬼手朱謙', text: '跟鬼手對個話' },
    { article: 7, articleTitle: '江東', location: null, text: '鬼手離隊了' },
  ],
  wuxue: [
    {
      entry: {
        id: '摘星手',
        category: '指法',
        page: 12,
        stars: 6,
        power: 260,
        requires: ['指法≥120'],
        bonus: '攻擊+3/級，共20級',
        range: '2格內單體攻擊',
        trait: '鬼手',
        effect: '偷取率+10%',
        source: '江南-王公廟：跟鬼手朱謙學',
        implemented: true,
      },
      stats: [{ stat: '指法', operator: 'AtLeast', value: 120 }],
      notes: [],
      recommended: false,
    },
  ],
  loadout: [
    {
      item: {
        id: '妙手空空',
        category: '武功',
        fromEvent: 'a04-12',
        trait: null,
        requires: [],
        routes: [],
        advice: '全收集必備',
        endgame: true,
      },
      sourceTitle: '收江南鬼手朱謙',
      sourceArticle: 4,
    },
  ],
}

const fetchMock = vi.fn()

async function render(query = '?q=鬼手') {
  const router: Router = createRouter({ history: createMemoryHistory(), routes })
  await router.push(`/search${query}`)
  await router.isReady()

  const wrapper = mount(SearchView, { global: { plugins: [router] } })
  await flushPromises()

  return { wrapper, router }
}

beforeEach(() => {
  fetchMock.mockReset()
  fetchMock.mockImplementation(async () => ({ ok: true, json: async () => results }))
  vi.stubGlobal('fetch', fetchMock)
  vi.useFakeTimers({ shouldAdvanceTime: true })
})

afterEach(() => {
  vi.useRealTimers()
  vi.unstubAllGlobals()
})

describe('搜尋頁', () => {
  it('網址帶著關鍵字進來就直接搜', async () => {
    const { wrapper } = await render()

    expect(fetchMock).toHaveBeenCalledWith(
      `/api/search?q=${encodeURIComponent('鬼手')}`,
      expect.anything(),
    )
    expect(wrapper.find('.search-input').element).toHaveProperty('value', '鬼手')
  })

  it('武學與配裝各自成一區，都排在原文上面', async () => {
    const { wrapper } = await render()

    const headings = wrapper.findAll('h2').map((h) => h.text())
    expect(headings).toEqual(['武學（1）', '配裝（1）', '原文（3）'])
  })

  it('連去配裝表時把關鍵字帶過去', async () => {
    const { wrapper } = await render()

    const link = wrapper.findAll('a').find((a) => a.text() === '妙手空空')
    expect(link?.attributes('href')).toBe(`/loadout?q=${encodeURIComponent('鬼手')}`)
  })

  it('連去武學列表時把關鍵字帶過去', async () => {
    const { wrapper } = await render()

    const link = wrapper.findAll('a').find((a) => a.text() === '摘星手')
    expect(link?.attributes('href')).toBe(`/wuxue?q=${encodeURIComponent('鬼手')}`)
  })

  it('武學那張卡講得出星級與去哪學', async () => {
    const { wrapper } = await render()

    const card = wrapper.get('.panel .hit-kit')
    expect(card.text()).toContain('指法')
    expect(card.text()).toContain('★6')
    expect(card.text()).toContain('王公廟')
  })

  it('原文命中依篇分組，段落全文照登', async () => {
    const { wrapper } = await render()

    const sections = wrapper.findAll('.section-title').map((s) => s.text())
    expect(sections).toEqual(['第 4 篇 江南', '第 7 篇 江東'])

    // 前面幾篇累計還不到 12 段，所以兩篇都是開的
    expect(wrapper.text()).toContain('去王公廟觸發鬼手劇情')
    expect(wrapper.text()).toContain('鬼手離隊了')
  })

  it('累計超過門檻的篇先收起來', async () => {
    const many = Array.from({ length: 15 }, (_, i) => ({
      article: 4,
      articleTitle: '江南',
      location: null,
      text: `第 ${i} 段`,
    }))
    fetchMock.mockImplementation(async () => ({
      ok: true,
      json: async () => ({ ...results, articles: [...many, results.articles[2]] }),
    }))

    const { wrapper } = await render()

    const marks = wrapper.findAll('.section-mark').map((m) => m.text())
    expect(marks).toEqual(['▾', '▸'])
  })

  it('連回原文時把關鍵字帶過去', async () => {
    const { wrapper } = await render()

    const link = wrapper.findAll('a').find((a) => a.text().includes('在原文裡看這一篇'))
    expect(link?.attributes('href')).toBe(`/articles/4?q=${encodeURIComponent('鬼手')}`)
  })

  it('打字之後把關鍵字寫進網址，而且是 replace', async () => {
    const { wrapper, router } = await render('')

    const replace = vi.spyOn(router, 'replace')
    await wrapper.find('.search-input').setValue('妙手')

    // debounce：還沒到時間就不該動網址，不然一個字一筆歷史
    expect(replace).not.toHaveBeenCalled()

    await vi.advanceTimersByTimeAsync(300)
    expect(replace).toHaveBeenCalledWith({ name: 'search', query: { q: '妙手' } })
  })

  it('沒打字時說清楚搜的範圍，不發請求', async () => {
    const { wrapper } = await render('')

    expect(wrapper.find('.status').text()).toContain('原文、武學與配裝會一起搜')
  })

  it('零命中時說得出搜的是什麼', async () => {
    fetchMock.mockImplementation(async () => ({
      ok: true,
      json: async () => ({ query: '沒這東西', articles: [], wuxue: [], loadout: [] }),
    }))

    const { wrapper } = await render('?q=沒這東西')

    expect(wrapper.find('.status').text()).toContain('沒這東西')
  })
})
