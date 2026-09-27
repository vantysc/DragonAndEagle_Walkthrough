import { flushPromises, mount, type VueWrapper } from '@vue/test-utils'
import { createPinia } from 'pinia'
import { afterEach, beforeEach, describe, expect, it, onTestFinished, vi } from 'vitest'
import { createMemoryHistory, createRouter } from 'vue-router'
import type { WuxueEntry, WuxueRow } from '@/api/wuxue'
import { routes } from '@/router'
import { SAVE_KEY } from '@/stores/progress'
import WuxueListView from './WuxueListView.vue'

function anEntry(over: Partial<WuxueEntry> = {}): WuxueEntry {
  return {
    id: '細斟北斗劍法',
    category: '劍法',
    page: 2,
    stars: 5,
    power: 225,
    requires: ['悟性≥20'],
    bonus: '攻擊+3/級、劍法+2/級，共20級',
    range: '3格內單體攻擊',
    trait: '七星劍意',
    effect: '暴擊率+5%',
    source: '荊襄支線-幽谷：拿劍譜',
    implemented: true,
    ...over,
  }
}

const row = (over: Partial<WuxueEntry> = {}, rest: Partial<Omit<WuxueRow, 'entry'>> = {}): WuxueRow => ({
  entry: anEntry(over),
  stats: [{ stat: '悟性', operator: 'AtLeast', value: 20 }],
  notes: [],
  recommended: true,
  ...rest,
})

const fetchMock = vi.fn()

function respondWith(rows: WuxueRow[]) {
  fetchMock.mockResolvedValue({ ok: true, json: async () => rows })
}

/** 只看列出來的武學名。整頁 text() 會掃到說明文字裡舉例的招式名，掃出假的命中。 */
const listed = (wrapper: VueWrapper) => wrapper.findAll('.wuxue-name').map((n) => n.text())

function checkbox(wrapper: VueWrapper, label: string) {
  const line = wrapper.findAll('.check-line').find((l) => l.text() === label)
  if (!line) throw new Error(`畫面上沒有「${label}」這個開關`)

  return line.get('input')
}

function categoryChip(wrapper: VueWrapper, label: string) {
  const chip = wrapper.findAll('.choice-chip').find((c) => c.text().startsWith(label))
  if (!chip) throw new Error(`畫面上沒有「${label}」這顆分類膠囊`)

  return chip.get('input')
}

const sortHead = (wrapper: VueWrapper, label: string) => {
  const head = wrapper.findAll('.sort-head').find((h) => h.text().startsWith(label))
  if (!head) throw new Error(`表頭沒有「${label}」這一欄`)

  return head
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
  await router.push(`/wuxue${query}`)
  await router.isReady()

  const wrapper = mount(WuxueListView, { global: { plugins: [router, createPinia()] } })
  await flushPromises()

  return wrapper
}

beforeEach(() => {
  localStorage.clear()
  fetchMock.mockReset()
  respondWith([row()])
  vi.stubGlobal('fetch', fetchMock)
})

afterEach(() => vi.unstubAllGlobals())

describe('武學列表', () => {
  it('一列講得出名稱、分類、星級、威力與那六段詳情', async () => {
    const wrapper = await render()

    const cells = wrapper.get('tbody tr')
    expect(cells.get('.wuxue-name').text()).toBe('細斟北斗劍法')
    expect(cells.get('.cat-pill').text()).toBe('劍法')
    // 星級是 1–10，所以是一顆星加數字，不是五顆星
    expect(cells.get('.col-stars').text()).toBe('★5')
    expect(cells.get('.col-power').text()).toBe('225')

    const detail = cells.get('.col-detail').text()
    expect(detail).toContain('【特性】')
    expect(detail).toContain('七星劍意')
    expect(detail).toContain('幽谷')

    // 條件掛在名稱那一格，跟配裝表的 requires 同一種膠囊
    expect(cells.get('.wuxue-reqs').text()).toContain('悟性≥20')
  })

  it('分類排在第一欄，顏色掛在膠囊上', async () => {
    const wrapper = await render()

    // 沒有另外開一欄圖示：375 個小圖都嵌在原表的長截圖裡，裁不出來，那一欄只會是空白
    expect(wrapper.findAll('thead th').map((h) => h.text())).toEqual([
      '分類⇅',
      '名稱⇅',
      '星級⇅',
      '威力⇅',
      '武學詳情',
    ])

    expect(wrapper.get('tbody tr td:first-child .cat-pill').classes()).toContain('ink-jian')
  })

  it('分類是單選，按鈕上的筆數不跟著篩選跑', async () => {
    respondWith([row(), row({ id: '天羅刀法', category: '刀法' })])

    const wrapper = await render()
    expect(listed(wrapper)).toEqual(['細斟北斗劍法', '天羅刀法'])

    await categoryChip(wrapper, '刀法').setValue(true)
    expect(listed(wrapper)).toEqual(['天羅刀法'])

    // 筆數是拿全部算的：會跟著篩選跳動的數字沒辦法拿來比較
    expect(wrapper.findAll('.choice-chip').map((c) => c.text())).toContain('劍法 1')

    await categoryChip(wrapper, '全部').setValue(true)
    expect(listed(wrapper)).toEqual(['細斟北斗劍法', '天羅刀法'])
  })

  it('攻略推薦只留也收在配裝表裡的那些', async () => {
    respondWith([row(), row({ id: '太玄劍法' }, { recommended: false })])

    const wrapper = await render()
    expect(listed(wrapper)).toHaveLength(2)

    await checkbox(wrapper, '攻略推薦').setValue(true)
    expect(listed(wrapper)).toEqual(['細斟北斗劍法'])
  })

  it('5★ 以上把低星與未實裝的一起收起來', async () => {
    respondWith([
      row({ id: '太玄劍法', stars: 8 }),
      row({ id: '基礎劍法', stars: 3 }),
      row({ id: '凌雁功', stars: null, power: null, implemented: false }, { stats: [] }),
    ])

    const wrapper = await render()

    await checkbox(wrapper, '5★ 以上').setValue(true)
    // 未實裝那幾部沒有星級，本來就沒有評價可以比
    expect(listed(wrapper)).toEqual(['太玄劍法'])
  })

  it('沒填屬性時「目前可學」不亂篩，而且說得出還缺哪幾個數字', async () => {
    // 這是這個篩選最容易壞的方向：把「站不知道」當成「你學不起來」，整份圖鑑會空掉
    respondWith([row(), row({ id: '太玄劍法' }, { stats: [{ stat: '劍法', operator: 'AtLeast', value: 180 }] })])

    const wrapper = await render()

    await checkbox(wrapper, '目前可學').setValue(true)
    expect(listed(wrapper)).toEqual(['細斟北斗劍法', '太玄劍法'])

    const hints = wrapper.findAll('.hint').map((h) => h.text())
    expect(hints.some((h) => h.includes('悟性') && h.includes('劍法'))).toBe(true)
  })

  it('填了屬性之後「目前可學」只藏明確不夠的那些', async () => {
    localStorage.setItem(SAVE_KEY, JSON.stringify({ stats: { 劍法: 60 } }))
    respondWith([
      row({ id: '基礎劍法' }, { stats: [{ stat: '劍法', operator: 'AtLeast', value: 20 }] }),
      row({ id: '太玄劍法' }, { stats: [{ stat: '劍法', operator: 'AtLeast', value: 180 }] }),
      // 沒有數值的前提永遠不擋——它掉進來的話整批佛門武學會被篩掉
      row({ id: '大金剛神力' }, { stats: [], notes: ['特性·佛家根基'] }),
    ])

    const wrapper = await render()

    await checkbox(wrapper, '目前可學').setValue(true)
    expect(listed(wrapper)).toEqual(['基礎劍法', '大金剛神力'])
  })

  it('「目前可學」不列未實裝的那些', async () => {
    respondWith([
      row(),
      row({ id: '凌雁功', stars: null, power: null, implemented: false }, { stats: [] }),
    ])

    const wrapper = await render()

    await checkbox(wrapper, '目前可學').setValue(true)
    expect(listed(wrapper)).toEqual(['細斟北斗劍法'])
  })

  it('「未實裝」只列未實裝的那些', async () => {
    respondWith([
      row(),
      row({ id: '凌雁功', stars: null, power: null, implemented: false }, { stats: [] }),
    ])

    const wrapper = await render()

    await checkbox(wrapper, '未實裝').setValue(true)
    expect(listed(wrapper)).toEqual(['凌雁功'])
  })

  it('點欄位標題排序，第三次回到原表順序', async () => {
    respondWith([
      row({ id: '甲劍法', page: 1, stars: 3 }),
      row({ id: '乙劍法', page: 2, stars: 9 }),
      row({ id: '丙劍法', page: 3, stars: 6 }),
    ])

    const wrapper = await render()
    expect(listed(wrapper)).toEqual(['甲劍法', '乙劍法', '丙劍法'])

    // 星級第一下就降冪：會來點這一欄的人要的是「最強的排最上面」
    await sortHead(wrapper, '星級').trigger('click')
    expect(listed(wrapper)).toEqual(['乙劍法', '丙劍法', '甲劍法'])

    await sortHead(wrapper, '星級').trigger('click')
    expect(listed(wrapper)).toEqual(['甲劍法', '丙劍法', '乙劍法'])

    await sortHead(wrapper, '星級').trigger('click')
    expect(listed(wrapper)).toEqual(['甲劍法', '乙劍法', '丙劍法'])
  })

  it('排序時未實裝的那些排最後，不管升冪降冪', async () => {
    // null 不是一個很小的數字。把它當 0 排，升冪時整批未實裝的會佔住整個畫面
    respondWith([
      row({ id: '凌雁功', stars: null, power: null, implemented: false }, { stats: [] }),
      row({ id: '基礎劍法', stars: 3 }),
      row({ id: '太玄劍法', stars: 8 }),
    ])

    const wrapper = await render()

    await sortHead(wrapper, '星級').trigger('click')
    expect(listed(wrapper)).toEqual(['太玄劍法', '基礎劍法', '凌雁功'])

    await sortHead(wrapper, '星級').trigger('click')
    expect(listed(wrapper)).toEqual(['基礎劍法', '太玄劍法', '凌雁功'])
  })

  it('搜名稱是就地篩，不動網址', async () => {
    respondWith([row(), row({ id: '天羅刀法', category: '刀法' })])

    const wrapper = await render()

    await wrapper.get('.name-search input').setValue('刀')
    expect(listed(wrapper)).toEqual(['天羅刀法'])
    expect(wrapper.vm.$route.fullPath).toBe('/wuxue')
  })

  it('未實裝的那一列標出來，星級與威力都是「—」', async () => {
    respondWith([
      row(
        { id: '凌雁功', stars: null, power: null, bonus: null, range: null, trait: null, effect: null, source: '主角無法獲取', implemented: false },
        { stats: [], notes: [], recommended: false },
      ),
    ])

    const wrapper = await render()

    const tr = wrapper.get('tbody tr')
    expect(tr.classes()).toContain('row-unimplemented')
    expect(tr.text()).toContain('未實裝')
    expect(tr.get('.col-stars').text()).toBe('—')
    expect(tr.get('.col-power').text()).toBe('—')
    expect(tr.get('.col-detail').text()).toContain('主角無法獲取')
  })

  it('威力 0 顯示「—」，但排序時它還是 0', async () => {
    // 心法與絕學的威力就是 0，跟未實裝的「不知道」畫面上一樣，資料上不一樣
    respondWith([row({ id: '易筋經', category: '功法', power: 0 }), row({ id: '太玄劍法', power: 550 })])

    const wrapper = await render()
    expect(wrapper.get('tbody tr .col-power').text()).toBe('—')

    await sortHead(wrapper, '威力').trigger('click')
    expect(listed(wrapper)).toEqual(['太玄劍法', '易筋經'])

    // 0 是實值，所以升冪時它排在前面，不會跟 null 一樣被推到最後
    await sortHead(wrapper, '威力').trigger('click')
    expect(listed(wrapper)).toEqual(['易筋經', '太玄劍法'])
  })

  it('從搜尋帶關鍵字進來會標出命中，但不篩掉別的', async () => {
    respondWith([row(), row({ id: '天羅刀法', category: '刀法', trait: '天羅地網' })])

    const wrapper = await render(`?q=${encodeURIComponent('七星劍意')}`)

    // 搜尋比對的是特性與獲取處，這一頁的搜尋框只認名稱——拿 ?q= 去篩會落地一片空白
    expect(listed(wrapper)).toHaveLength(2)
    expect(wrapper.findAll('mark.hit').map((m) => m.text())).toEqual(['七星劍意'])
  })

  it('搜尋結果點的是哪一部就捲到哪一部，不是捲到第一個命中處', async () => {
    // 查「北斗」時，排在前面的那部獲取處也寫著這兩個字
    respondWith([row({ id: '天羅刀法', category: '刀法', source: '北斗門的藏經閣' }), row()])
    const scroll = watchScrolls()

    const wrapper = await render(`?q=${encodeURIComponent('北斗')}#${encodeURIComponent('細斟北斗劍法')}`)

    expect(wrapper.get('mark.hit').element.closest('tr')?.id).toBe('天羅刀法')

    // 捲的是整列而不是那個字：手機上表是橫著捲的，對準整列才會連左邊的分類與名稱一起看到
    const named = wrapper.findAll('tbody tr.is-target')
    expect(named.map((tr) => tr.get('.wuxue-name').text())).toEqual(['細斟北斗劍法'])
    expect(scroll).toHaveBeenCalledTimes(1)
    expect(scroll.mock.contexts[0]).toBe(named[0]!.element)
  })

  it('筆數由實際資料算出來，不寫死', async () => {
    respondWith([
      row(),
      row({ id: '凌雁功', stars: null, power: null, implemented: false }, { stats: [] }),
    ])

    const wrapper = await render()

    expect(wrapper.get('.eyebrow').text()).toBe('全 2 部・未實裝 1 部・列出 2 部')

    // 「列出」跟著篩選跑，全部與未實裝是整份資料的數字，不動
    await checkbox(wrapper, '未實裝').setValue(true)
    expect(wrapper.get('.eyebrow').text()).toBe('全 2 部・未實裝 1 部・列出 1 部')
  })

  it('讀不到就說讀不到，不要留白畫面', async () => {
    fetchMock.mockResolvedValue({ ok: false, status: 500 })

    const wrapper = await render()

    expect(wrapper.get('.status-error').text()).toContain('500')
  })
})
