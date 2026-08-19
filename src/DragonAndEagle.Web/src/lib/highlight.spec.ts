import { describe, expect, it } from 'vitest'
import { highlight } from './highlight'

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
