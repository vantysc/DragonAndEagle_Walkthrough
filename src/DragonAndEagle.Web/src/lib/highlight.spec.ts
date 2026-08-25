import { describe, expect, it } from 'vitest'
import { highlight, segment } from './highlight'

function proseWith(html: string): HTMLElement {
  const root = document.createElement('div')
  root.innerHTML = html
  return root
}

describe('命中標記', () => {
  it('把命中的字包成 mark 並回傳第一個', () => {
    const root = proseWith('<p>去王公廟觸發鬼手劇情</p><p>跟鬼手對話</p>')

    const first = highlight(root, '鬼手')

    expect(root.querySelectorAll('mark.hit')).toHaveLength(2)
    expect(first?.textContent).toBe('鬼手')
    expect(first?.closest('p')?.textContent).toBe('去王公廟觸發鬼手劇情')
  })

  it('同一段裡出現兩次也都標得到', () => {
    const root = proseWith('<p>鬼手是功能性隊友 鬼手是唯一選擇</p>')

    highlight(root, '鬼手')

    expect(root.querySelectorAll('mark.hit')).toHaveLength(2)
    expect(root.textContent).toBe('鬼手是功能性隊友 鬼手是唯一選擇')
  })

  it('不會咬進標籤屬性裡', () => {
    // 這正是不走字串取代的理由：搜「img」會把 src 打爛成半個標籤
    const root = proseWith('<p>看圖</p><img src="/img/04/016.jpg" alt="Image 16">')

    highlight(root, 'img')

    expect(root.querySelector('img')?.getAttribute('src')).toBe('/img/04/016.jpg')
    expect(root.querySelectorAll('mark.hit')).toHaveLength(0)
  })

  it('英數不分大小寫', () => {
    const root = proseWith('<p>BOSS 戰</p>')

    expect(highlight(root, 'boss')?.textContent).toBe('BOSS')
  })

  it('沒打字就什麼都不動', () => {
    const root = proseWith('<p>原封不動</p>')

    expect(highlight(root, '   ')).toBeNull()
    expect(root.innerHTML).toBe('<p>原封不動</p>')
  })

  it('搜不到就不留任何 mark', () => {
    const root = proseWith('<p>原封不動</p>')

    expect(highlight(root, '沒這個字')).toBeNull()
    expect(root.querySelectorAll('mark')).toHaveLength(0)
  })
})

describe('切成命中片段', () => {
  it('前中後三段都切得出來', () => {
    expect(segment('過渡期就靠大夏劍撐著', '大夏劍')).toEqual([
      { text: '過渡期就靠', hit: false },
      { text: '大夏劍', hit: true },
      { text: '撐著', hit: false },
    ])
  })

  it('整段就是命中時不會多出空片段', () => {
    expect(segment('大夏劍', '大夏劍')).toEqual([{ text: '大夏劍', hit: true }])
  })

  it('英數不分大小寫，但回的是原本的寫法', () => {
    expect(segment('打 BOSS 用', 'boss')).toEqual([
      { text: '打 ', hit: false },
      { text: 'BOSS', hit: true },
      { text: ' 用', hit: false },
    ])
  })

  it('沒打字就原樣一段', () => {
    expect(segment('原封不動', '  ')).toEqual([{ text: '原封不動', hit: false }])
  })
})
