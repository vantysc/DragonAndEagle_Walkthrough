import { flushPromises, mount, type VueWrapper } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, onTestFinished, vi } from 'vitest'
import { createMemoryHistory, createRouter } from 'vue-router'
import type { LoadoutEntry, LoadoutItem, Vocabulary } from '@/api/plan'
import { routes } from '@/router'
import LoadoutView from './LoadoutView.vue'

function anItem(over: Partial<LoadoutItem> = {}): LoadoutItem {
  return {
    id: '細斟北斗劍法',
    category: '武功',
    fromEvent: 'a05-20',
    trait: '七星劍意：劍法傷害+10、攻擊+5%',
    requires: ['悟性≥20'],
    routes: [],
    advice: '主角的主力劍法，帶到最後。',
    endgame: true,
    ...over,
  }
}

const entry = (over: Partial<LoadoutItem> = {}): LoadoutEntry => ({
  item: anItem(over),
  sourceTitle: '幽谷拿劍譜',
  sourceArticle: 5,
})

const fetchMock = vi.fn()

/** 兩支 GET：/api/loadout 與 /api/vocabulary，看網址分。 */
function respondWith(entries: LoadoutEntry[], vocabulary: Vocabulary = { routes: [], origins: [] }) {
  fetchMock.mockImplementation((url: string) =>
    Promise.resolve({
      ok: true,
      json: async () => (url.includes('loadout') ? entries : vocabulary),
    }),
  )
}

/** 只看列出來的品名。整頁 text() 會掃到說明文字裡舉例的裝備名，掃出假的命中。 */
const listed = (wrapper: VueWrapper) => wrapper.findAll('.kit-name').map((n) => n.text())

/** 路線膠囊也是 checkbox，所以這兩個開關都要指名道姓地取，不能用 input[type=checkbox]。 */
const endgameToggle = (wrapper: VueWrapper) => wrapper.get('.check-line input')

function routeChip(wrapper: VueWrapper, route: string) {
  const chip = wrapper.findAll('.choice-chip').find((c) => c.text() === route)
  if (!chip) throw new Error(`畫面上沒有「${route}」這顆路線膠囊`)

  return chip.get('input')
}

/** jsdom 沒有 scrollIntoView。裝一個記得住「捲到了誰」的，這一則測完就拆掉。 */
function watchScrolls() {
  const scroll = vi.fn()
  Element.prototype.scrollIntoView = scroll
  onTestFinished(() => {
    Reflect.deleteProperty(Element.prototype, 'scrollIntoView')
  })

  return scroll
}

async function render(query = '') {
  const router = createRouter({ history: createMemoryHistory(), routes })
  await router.push(`/loadout${query}`)
  await router.isReady()

  const wrapper = mount(LoadoutView, { global: { plugins: [router] } })
  await flushPromises()

  return wrapper
}

beforeEach(() => {
  fetchMock.mockReset()
  respondWith([entry()])
  vi.stubGlobal('fetch', fetchMock)
})

afterEach(() => vi.unstubAllGlobals())

describe('配裝表', () => {
  it('列出項目、帶的特性、條件與取得處', async () => {
    const wrapper = await render()

    const kit = wrapper.get('.kit')
    expect(kit.text()).toContain('細斟北斗劍法')
    expect(kit.text()).toContain('七星劍意')
    expect(kit.text()).toContain('悟性≥20')
    expect(kit.text()).toContain('幽谷拿劍譜')
    expect(kit.get('a').attributes('href')).toBe('/articles/5')
  })

  it('依類別分組，順序固定：先學什麼再穿什麼', async () => {
    respondWith([
      entry({ id: '奇魄古玉', category: '裝備' }),
      entry({ id: '羽衣心法', category: '心法' }),
      entry({ id: '細斟北斗劍法', category: '武功' }),
    ])

    const wrapper = await render()

    expect(wrapper.findAll('.kit-cat-name').map((h) => h.text())).toEqual(['心法', '武功', '裝備'])
    expect(wrapper.findAll('.count-pill').map((c) => c.text())).toEqual(['1', '1', '1'])
  })

  it('預設只給終局那一份——那正是使用者問的問題', async () => {
    respondWith([
      entry({ id: '細斟北斗劍法', endgame: true }),
      entry({ id: '大夏劍', category: '裝備', endgame: false }),
    ])

    const wrapper = await render()
    expect(listed(wrapper)).toEqual(['細斟北斗劍法'])

    await endgameToggle(wrapper).setValue(false)
    expect(listed(wrapper)).toEqual(['細斟北斗劍法', '大夏劍'])
  })

  it('選了路線就只留通用的加那幾條線專屬的', async () => {
    respondWith(
      [
        entry({ id: '羽衣寶典', routes: ['羽衣線'] }),
        entry({ id: '細斟北斗劍法', routes: [] }),
      ],
      { routes: ['江湖線', '羽衣線'], origins: [] },
    )

    const wrapper = await render()
    expect(listed(wrapper)).toEqual(['羽衣寶典', '細斟北斗劍法'])

    await routeChip(wrapper, '江湖線').setValue(true)
    expect(listed(wrapper)).toEqual(['細斟北斗劍法'])

    // 複選是聯集，不是交集——同時比兩條線的人要兩邊的東西都看得到
    await routeChip(wrapper, '羽衣線').setValue(true)
    expect(listed(wrapper)).toEqual(['羽衣寶典', '細斟北斗劍法'])
  })

  it('整類被篩光要講出來，不要留一片沉默的空白', async () => {
    // 前五篇拿得到的特性都不是帶到最後的那種，所以終局表裡一個特性都沒有。
    // 不講的話會被讀成「這個遊戲的特性不重要」。
    respondWith([
      entry({ id: '細斟北斗劍法', endgame: true }),
      entry({ id: '江湖保命', category: '特性', endgame: false }),
    ])

    const wrapper = await render()
    expect(wrapper.get('.coverage').text()).toContain('特性')

    await endgameToggle(wrapper).setValue(false)
    expect(wrapper.findAll('.coverage')).toHaveLength(0)
  })

  it('從搜尋帶關鍵字進來會標出命中', async () => {
    respondWith([entry({ id: '大夏劍', category: '裝備', advice: '過渡期就靠大夏劍' })])

    const wrapper = await render(`?q=${encodeURIComponent('大夏劍')}`)

    // 品名與說明兩處都要標，不然使用者不知道為什麼這件會被搜出來
    expect(wrapper.findAll('mark.hit').map((m) => m.text())).toEqual(['大夏劍', '大夏劍'])
  })

  it('從搜尋帶關鍵字進來就先關掉終局篩選', async () => {
    // 不關的話，命中的若是過渡期的東西，落地是一片空白——看起來像搜尋在騙人
    respondWith([entry({ id: '大夏劍', category: '裝備', endgame: false })])

    const wrapper = await render(`?q=${encodeURIComponent('大夏劍')}`)

    expect(listed(wrapper)).toEqual(['大夏劍'])
    expect(endgameToggle(wrapper).element).toHaveProperty('checked', false)
  })

  it('搜尋結果點的是哪一件就捲到哪一件，不是捲到第一個命中處', async () => {
    // 需求裡的例子：查「大黃狗」點銅鈴鐺。狂風絕塵功的說明也寫著大黃狗，而且武功排在裝備前面
    respondWith([
      entry({ id: '狂風絕塵功', advice: '現在只有大黃狗學得會。' }),
      entry({ id: '銅鈴鐺', category: '裝備', advice: '大黃狗的專屬裝備。' }),
    ])
    const scroll = watchScrolls()

    const wrapper = await render(`?q=${encodeURIComponent('大黃狗')}#${encodeURIComponent('銅鈴鐺')}`)

    expect(wrapper.get('mark.hit').element.closest('.kit')?.id).toBe('狂風絕塵功')

    const named = wrapper.findAll('.kit.is-target')
    expect(named.map((kit) => kit.get('.kit-name').text())).toEqual(['銅鈴鐺'])
    expect(scroll).toHaveBeenCalledTimes(1)
    expect(scroll.mock.contexts[0]).toBe(named[0]!.element)
  })

  it('讀不到就說讀不到，不要留白畫面', async () => {
    fetchMock.mockResolvedValue({ ok: false, status: 500 })

    const wrapper = await render()

    expect(wrapper.get('.status-error').text()).toContain('500')
  })
})
