import { flushPromises, mount, type VueWrapper } from '@vue/test-utils'
import { createPinia } from 'pinia'
import { afterEach, beforeEach, describe, expect, it, onTestFinished, vi } from 'vitest'
import { createMemoryHistory, createRouter } from 'vue-router'
import type { CompanionEntry, CompanionJoin, CompanionRow } from '@/api/companions'
import { routes } from '@/router'
import { SAVE_KEY } from '@/stores/progress'
import CompanionListView from './CompanionListView.vue'

function anEntry(over: Partial<CompanionEntry> = {}): CompanionEntry {
  return {
    id: '朱謙',
    title: '江南鬼手',
    aliases: ['鬼手'],
    page: 10,
    row: 1,
    routes: ['破廟線', '羽衣線'],
    outsideCodex: false,
    age: '20',
    stance: '宋',
    identity: '江南神偷',
    bio: '自小與母親相依為命。',
    stats: { 等級: 20, 氣血: 440, 道德: 4, 盜術: 94 },
    statsNote: null,
    traits: [{ name: '進退有道', effect: '擊殺敵人後額外移動1次' }],
    traitsNote: null,
    wuxue: [{ stars: 3, name: '妙手空空', note: '戰鬥中偷取敵人物品' }],
    wuxueNote: null,
    join: '到江夏渡口，幫江南鬼手趕雞選「圖利」。',
    note: null,
    recruitable: true,
    leaves: false,
    filler: false,
    recommend: null,
    joins: [],
    portrait: 'img/companions/10-1.jpg',
    ...over,
  }
}

const row = (
  over: Partial<CompanionEntry> = {},
  rest: Partial<Omit<CompanionRow, 'entry'>> = {},
): CompanionRow => ({
  entry: anEntry(over),
  joins: [],
  recommend: null,
  ...rest,
})

const aJoin = (over: Partial<CompanionJoin> = {}): CompanionJoin => ({
  unlock: '鬼手入隊',
  eventId: 'a03-20',
  eventTitle: '江夏渡口',
  article: 3,
  branch: true,
  ...over,
})

/** 一個只在衡山線、跟朱謙哪裡都不重疊的人。篩選測試拿他當對照組。 */
const hengshan = (over: Partial<CompanionEntry> = {}, rest: Partial<Omit<CompanionRow, 'entry'>> = {}) =>
  row(
    {
      id: '陸煙寺',
      title: '衡山五俠',
      aliases: [],
      page: 10,
      row: 4,
      routes: ['衡山線'],
      portrait: 'img/companions/10-4.jpg',
      ...over,
    },
    rest,
  )

const fetchMock = vi.fn()

function respondWith(rows: CompanionRow[]) {
  fetchMock.mockResolvedValue({ ok: true, json: async () => rows })
}

/** 只看列出來的名字。整頁 text() 會掃到說明文字與別名，掃出假的命中。 */
const listed = (wrapper: VueWrapper) => wrapper.findAll('.mate-name').map((n) => n.text())

/** 兩排膠囊都有「全部」，所以要先認是哪一排。 */
function chip(wrapper: VueWrapper, field: string, label: string) {
  const group = wrapper.findAll('.field').find((f) => f.find('.field-label').text() === field)
  if (!group) throw new Error(`篩選面板上沒有「${field}」這一排`)

  const found = group.findAll('.choice-chip').find((c) => c.text().startsWith(label))
  if (!found) throw new Error(`「${field}」那一排沒有「${label}」這顆膠囊`)

  return found.get('input')
}

function checkbox(wrapper: VueWrapper, label: string) {
  const line = wrapper.findAll('.check-line').find((l) => l.text() === label)
  if (!line) throw new Error(`畫面上沒有「${label}」這個開關`)

  return line.get('input')
}

const sortHead = (wrapper: VueWrapper, label: string) => {
  const head = wrapper.findAll('.sort-head').find((h) => h.text().startsWith(label))
  if (!head) throw new Error(`表頭沒有「${label}」這一欄`)

  return head
}

/** 某人名字底下那一疊標籤。 */
function tagsOf(wrapper: VueWrapper, name: string) {
  const tr = wrapper.findAll('tbody tr').find((r) => r.find('.mate-name').text() === name)
  if (!tr) throw new Error(`表上沒有「${name}」`)

  return tr.findAll('.mate-tags .tag').map((t) => t.text())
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
  await router.push(`/companions${query}`)
  await router.isReady()

  const wrapper = mount(CompanionListView, { global: { plugins: [router, createPinia()] } })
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

describe('隊友列表', () => {
  it('三欄是圖示、姓名與隊友詳情，只有姓名能排序', async () => {
    const wrapper = await render()

    expect(wrapper.findAll('thead th').map((h) => h.text())).toEqual(['圖示', '姓名⇅', '隊友詳情'])
    expect(wrapper.get('tbody tr').findAll('td')).toHaveLength(3)
  })

  it('一列講得出圖示、稱號、別名、路線與那幾段詳情', async () => {
    const wrapper = await render()

    const tr = wrapper.get('tbody tr')

    // 路徑是後端由頁碼與列號算的相對路徑，前端只補開頭的 /
    const img = tr.get('img.mate-portrait')
    expect(img.attributes('src')).toBe('/img/companions/10-1.jpg')
    expect(img.attributes('alt')).toBe('朱謙')
    // 整張人物卡的直幅，跟檔案一樣大
    expect(img.attributes('width')).toBe('122')
    expect(img.attributes('height')).toBe('250')

    expect(tr.findAll('.mate-col-name .mate-routes .tag-route').map((t) => t.text())).toEqual([
      '破廟線',
      '羽衣線',
    ])

    expect(tr.get('.mate-title').text()).toBe('江南鬼手')
    expect(tr.get('.mate-name').text()).toBe('朱謙')
    expect(tr.get('.mate-aliases').text()).toBe('又名 鬼手')

    const detail = tr.get('.mate-col-detail').text()
    expect(detail).toContain('【入隊】到江夏渡口')
    expect(detail).toContain('【特性】進退有道：擊殺敵人後額外移動1次')
    expect(detail).toContain('【武功】3★妙手空空（戰鬥中偷取敵人物品）')
    // 基本數值與技藝分兩行，照原表的順序
    expect(detail).toContain('【數值】等級 20　氣血 440　道德 4')
    expect(detail).toContain('【技藝】盜術 94')
    expect(detail).toContain('江南神偷・年齡 20・立場 宋')
    expect(detail).toContain('【小傳】自小與母親相依為命。')
  })

  it('姓名那一格由上往下讀：名字、路線、標籤', async () => {
    const recommend = { quote: '很強', eventId: 'a01-10', eventTitle: '破廟', article: 1 }

    respondWith([
      row(
        {
          id: '南無量劍神',
          title: null,
          aliases: [],
          routes: ['破廟線'],
          leaves: true,
          recommend: { quote: '很強', event: 'a01-10' },
        },
        { recommend },
      ),
    ])

    const wrapper = await render()

    const cell = wrapper.get('tbody .mate-col-name')
    expect(cell.findAll('.mate-name, .tag').map((el) => el.text())).toEqual([
      '南無量劍神',
      '破廟線',
      '攻略推薦',
      '會離隊',
    ])
  })

  it('路線是單選，跨線的人每條線都篩得到，按鈕上的人數不跟著篩選跑', async () => {
    respondWith([row(), hengshan()])

    const wrapper = await render()
    expect(listed(wrapper)).toEqual(['朱謙', '陸煙寺'])

    await chip(wrapper, '路線', '羽衣線').setValue(true)
    expect(listed(wrapper)).toEqual(['朱謙'])

    await chip(wrapper, '路線', '衡山線').setValue(true)
    expect(listed(wrapper)).toEqual(['陸煙寺'])

    // 人數是拿全部算的：會跟著篩選跳動的數字沒辦法拿來比較
    const counts = wrapper.findAll('.choice-chip').map((c) => c.text())
    expect(counts).toContain('破廟線 1')
    expect(counts).toContain('小江東線 0')

    await chip(wrapper, '路線', '全部').setValue(true)
    expect(listed(wrapper)).toEqual(['朱謙', '陸煙寺'])
  })

  it('標記照原表的字面篩，攻略推薦看的是站上的原文', async () => {
    const recommend = { quote: '很好用', eventId: 'a03-51', eventTitle: '三鬥坪水道', article: 3 }

    respondWith([
      row({ id: '黑無常', recommend: { quote: '很好用', event: 'a03-51' } }, { recommend }),
      row({ id: '胡半仙', filler: true }),
      row({ id: '北白地劍神', leaves: true }),
      row({ id: '林風眠', recruitable: false }),
      row({ id: '吳米可', outsideCodex: true }),
    ])

    const wrapper = await render()

    await chip(wrapper, '標記', '攻略推薦').setValue(true)
    expect(listed(wrapper)).toEqual(['黑無常'])

    await chip(wrapper, '標記', '湊數隊友').setValue(true)
    expect(listed(wrapper)).toEqual(['胡半仙'])

    await chip(wrapper, '標記', '會離隊').setValue(true)
    expect(listed(wrapper)).toEqual(['北白地劍神'])

    await chip(wrapper, '標記', '無法入隊').setValue(true)
    expect(listed(wrapper)).toEqual(['林風眠'])

    await chip(wrapper, '標記', '圖鑑外').setValue(true)
    expect(listed(wrapper)).toEqual(['吳米可'])

    await chip(wrapper, '標記', '全部').setValue(true)
    expect(listed(wrapper)).toHaveLength(5)
  })

  it('名字底下的標籤：推薦與已招募是苔綠，會離隊是胭脂，其餘是霧灰', async () => {
    const recommend = { quote: '很好用', eventId: 'a03-51', eventTitle: '三鬥坪水道', article: 3 }
    localStorage.setItem(SAVE_KEY, JSON.stringify({ unlocks: ['鬼手入隊'] }))

    respondWith([
      row({ leaves: true, filler: true }, { joins: [aJoin()], recommend }),
      hengshan({ recruitable: false, outsideCodex: true }),
    ])

    const wrapper = await render()

    expect(tagsOf(wrapper, '朱謙')).toEqual(['攻略推薦', '✓ 已招募', '會離隊', '湊數'])
    expect(tagsOf(wrapper, '陸煙寺')).toEqual(['無法入隊', '圖鑑外'])

    const inks = wrapper.findAll('tbody tr')[0]!.findAll('.mate-tags .tag').map((t) => t.classes())
    expect(inks[0]).toContain('tag-good')
    expect(inks[1]).toContain('tag-good')
    expect(inks[2]).toContain('tag-danger')
    expect(inks[3]).not.toContain('tag-good')
  })

  it('落在分歧上的入隊要看記下的選擇，光勾完成不算', async () => {
    // 那則事件有別的選項給不到他：完成了也可能是走了另一條
    respondWith([row({}, { joins: [aJoin({ branch: true })] })])
    localStorage.setItem(
      SAVE_KEY,
      JSON.stringify({ completed: [{ id: 'a03-20', title: '江夏渡口', order: 1 }] }),
    )

    const wrapper = await render()
    expect(tagsOf(wrapper, '朱謙')).not.toContain('✓ 已招募')
  })

  it('分歧上記下了那個選擇就算招到', async () => {
    respondWith([row({}, { joins: [aJoin({ branch: true })] })])
    localStorage.setItem(SAVE_KEY, JSON.stringify({ unlocks: ['鬼手入隊'] }))

    const wrapper = await render()
    expect(tagsOf(wrapper, '朱謙')).toContain('✓ 已招募')
  })

  it('每個選項都給得到的，勾了完成就算招到', async () => {
    respondWith([row({}, { joins: [aJoin({ branch: false })] })])
    localStorage.setItem(
      SAVE_KEY,
      JSON.stringify({ completed: [{ id: 'a03-20', title: '江夏渡口', order: 1 }] }),
    )

    const wrapper = await render()
    expect(tagsOf(wrapper, '朱謙')).toContain('✓ 已招募')
  })

  it('只看還沒招募的只藏算得出來的那些，對不上事件的人一律留著', async () => {
    localStorage.setItem(SAVE_KEY, JSON.stringify({ unlocks: ['鬼手入隊'] }))
    respondWith([
      row({}, { joins: [aJoin()] }),
      // 入隊事件對得上、但還沒走到
      row({ id: '黑無常' }, { joins: [aJoin({ unlock: '黑無常入隊', eventId: 'a03-51', branch: false })] }),
      // 對不上任何事件：站不知道他招到了沒，不能替玩家藏掉
      hengshan(),
    ])

    const wrapper = await render()

    await checkbox(wrapper, '只看還沒招募的').setValue(true)
    expect(listed(wrapper)).toEqual(['黑無常', '陸煙寺'])

    const hints = wrapper.findAll('.hint').map((h) => h.text())
    expect(hints.some((h) => h.includes('3 名裡只有 2 名'))).toBe(true)
  })

  it('搜姓名也認得別名與稱號，是就地篩，不動網址', async () => {
    respondWith([row(), hengshan()])

    const wrapper = await render()

    // 原文裡「鬼手」比本名還常見
    await wrapper.get('.name-search input').setValue('鬼手')
    expect(listed(wrapper)).toEqual(['朱謙'])

    await wrapper.get('.name-search input').setValue('衡山五俠')
    expect(listed(wrapper)).toEqual(['陸煙寺'])

    expect(wrapper.vm.$route.fullPath).toBe('/companions')
  })

  it('點姓名排序，第三次回到原表順序', async () => {
    // 挑筆畫、拼音與碼位排起來都一樣的字：測的是排序本身，不是這台機器的 ICU 用哪一種中文排序
    respondWith([row({ id: '石二' }), row({ id: '趙三' }), row({ id: '丁一' })])

    const wrapper = await render()

    await sortHead(wrapper, '姓名').trigger('click')
    expect(listed(wrapper)).toEqual(['丁一', '石二', '趙三'])

    await sortHead(wrapper, '姓名').trigger('click')
    expect(listed(wrapper)).toEqual(['趙三', '石二', '丁一'])

    await sortHead(wrapper, '姓名').trigger('click')
    expect(listed(wrapper)).toEqual(['石二', '趙三', '丁一'])
  })

  it('入隊事件連回原文，同一則事件只列一次', async () => {
    respondWith([
      row(
        {},
        {
          joins: [
            aJoin(),
            aJoin({ unlock: '鬼手歸隊' }),
            aJoin({ unlock: '鬼手歸隊', eventId: 'a05-10', eventTitle: '白鹿洞', article: 5 }),
          ],
        },
      ),
    ])

    const wrapper = await render()

    const from = wrapper.get('.mate-col-detail .kit-from')
    expect(from.text()).toContain('對應事件：「江夏渡口」・第 3 篇；「白鹿洞」・第 5 篇')
    expect(from.findAll('a').map((a) => a.attributes('href'))).toEqual(['/articles/3', '/articles/5'])
  })

  it('攻略推薦附上原句與出處', async () => {
    const recommend = {
      quote: '黑無常是前期最強暗器系隊友',
      eventId: 'a03-51',
      eventTitle: '三鬥坪水道',
      article: 3,
    }

    respondWith([row({ id: '黑無常', recommend: { quote: recommend.quote, event: 'a03-51' } }, { recommend })])

    const wrapper = await render()

    const quote = wrapper.get('.mate-recommend')
    expect(quote.text()).toContain('「黑無常是前期最強暗器系隊友」')
    expect(quote.text()).toContain('出自「三鬥坪水道」・第 3 篇')
    expect(quote.get('a').attributes('href')).toBe('/articles/3')
  })

  it('沒有清單時原表那句話就是整行，有清單時收在括號裡', async () => {
    respondWith([
      row({
        traits: [],
        traitsNote: '無戰鬥特性',
        wuxueNote: '竟然不會衡山劍法',
        stats: { 等級: 52 },
        statsNote: '武學技法設定未完成',
      }),
    ])

    const wrapper = await render()

    const detail = wrapper.get('tbody .mate-col-detail').text()
    expect(detail).toContain('【特性】無戰鬥特性')
    expect(detail).toContain('（竟然不會衡山劍法）')
    expect(detail).toContain('【技藝】武學技法設定未完成')
  })

  it('招不到的人什麼都沒有時，不留空的段落', async () => {
    respondWith([
      row({
        id: '林風眠',
        title: null,
        aliases: [],
        age: null,
        stance: null,
        identity: null,
        bio: null,
        stats: {},
        traits: [],
        wuxue: [],
        join: '不可入隊，在江湖線-加入白鹿洞書院時解鎖圖鑑。',
        recruitable: false,
      }),
    ])

    const wrapper = await render()

    const tr = wrapper.get('tbody tr')
    expect(tr.find('.mate-title').exists()).toBe(false)
    expect(tr.find('.mate-aliases').exists()).toBe(false)
    expect(tr.findAll('.mate-col-detail p').map((p) => p.text())).toEqual([
      '【入隊】不可入隊，在江湖線-加入白鹿洞書院時解鎖圖鑑。',
    ])
  })

  it('從搜尋帶關鍵字進來會標出命中，但不篩掉別的', async () => {
    respondWith([row(), hengshan({ traits: [{ name: '衡山門人', effect: '每次暴擊恢復自身1%氣血' }] })])

    const wrapper = await render(`?q=${encodeURIComponent('進退有道')}`)

    // 搜尋比對的是特性與入隊方法，這一頁的搜尋框只認名字——拿 ?q= 去篩會落地一片空白
    expect(listed(wrapper)).toHaveLength(2)
    expect(wrapper.findAll('mark.hit').map((m) => m.text())).toEqual(['進退有道'])
  })

  it('從搜尋帶別名進來，名字底下的「又名」也會標出來', async () => {
    const wrapper = await render(`?q=${encodeURIComponent('鬼手')}`)

    expect(wrapper.get('.mate-aliases mark.hit').text()).toBe('鬼手')
  })

  it('搜尋結果點的是誰就捲到誰，不是捲到第一個命中處', async () => {
    // 查「鬼手」時，排在朱謙前面的人詳情裡也寫著這兩個字
    respondWith([hengshan({ join: '在衡山腳下跟鬼手交過手之後。' }), row()])
    const scroll = watchScrolls()

    const wrapper = await render(`?q=${encodeURIComponent('鬼手')}#${encodeURIComponent('朱謙')}`)

    expect(wrapper.get('mark.hit').element.closest('tr')?.id).toBe('陸煙寺')

    const named = wrapper.findAll('tbody tr.is-target')
    expect(named.map((tr) => tr.get('.mate-name').text())).toEqual(['朱謙'])
    expect(scroll).toHaveBeenCalledTimes(1)
    expect(scroll.mock.contexts[0]).toBe(named[0]!.element)
  })

  it('沒指名是誰的話，照舊捲到第一個命中處', async () => {
    respondWith([hengshan({ join: '在衡山腳下跟鬼手交過手之後。' }), row()])
    const scroll = watchScrolls()

    const wrapper = await render(`?q=${encodeURIComponent('鬼手')}`)

    expect(wrapper.findAll('tbody tr.is-target')).toHaveLength(0)
    expect(scroll).toHaveBeenCalledTimes(1)
    expect(scroll.mock.contexts[0]).toBe(wrapper.get('mark.hit').element)
  })

  it('筆數由實際資料算出來，不寫死', async () => {
    respondWith([row(), hengshan({ recruitable: false })])

    const wrapper = await render()

    expect(wrapper.get('.eyebrow').text()).toBe('全 2 名・無法入隊 1 名')
  })

  it('讀不到就說讀不到，不要留白畫面', async () => {
    fetchMock.mockResolvedValue({ ok: false, status: 500 })

    const wrapper = await render()

    expect(wrapper.get('.status-error').text()).toContain('500')
  })
})
