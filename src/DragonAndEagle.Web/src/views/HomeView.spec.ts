import { mount } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'
import { createMemoryHistory, createRouter } from 'vue-router'
import { routes } from '@/router'
import HomeView from './HomeView.vue'

async function render() {
  const router = createRouter({ history: createMemoryHistory(), routes })
  await router.push('/')
  await router.isReady()

  return mount(HomeView, { global: { plugins: [router] } })
}

describe('首頁', () => {
  it('五個入口各自連得到自己那一頁', async () => {
    const wrapper = await render()

    const links = wrapper.findAll('.home-card')

    expect(links.map((a) => a.get('.home-title').text())).toEqual([
      '遊戲攻略',
      '進度追蹤',
      '武學列表',
      '配裝表',
      '網站搜尋',
    ])
    expect(links.map((a) => a.attributes('href'))).toEqual([
      '/articles',
      '/plan',
      '/wuxue',
      '/loadout',
      '/search',
    ])
  })

  it('每個入口都說得出它幫得上什麼忙', async () => {
    // 只有五個標題的話，「武學列表」跟「配裝表」差在哪要點進去才知道
    const wrapper = await render()

    expect(wrapper.findAll('.home-hint')).toHaveLength(5)
  })
})
