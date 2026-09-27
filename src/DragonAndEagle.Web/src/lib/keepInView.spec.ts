import { afterEach, describe, expect, it, vi } from 'vitest'
import { findAnchor, keepInView } from './keepInView'

/** jsdom 沒有 ResizeObserver，自己接一個假的，好手動觸發「版面又動了」。 */
function fakeResizeObserver() {
  const watchers = new Set<() => void>()

  class Fake {
    private callback: () => void

    constructor(callback: () => void) {
      this.callback = callback
    }

    observe() {
      watchers.add(this.callback)
    }

    disconnect() {
      watchers.delete(this.callback)
    }
  }

  vi.stubGlobal('ResizeObserver', Fake)

  return {
    resize: () => watchers.forEach((run) => run()),
    get watching() {
      return watchers.size
    },
  }
}

function target() {
  const container = document.createElement('div')
  const el = document.createElement('mark')
  el.scrollIntoView = vi.fn()
  container.append(el)

  return { container, el, scrolled: el.scrollIntoView as ReturnType<typeof vi.fn> }
}

afterEach(() => {
  vi.unstubAllGlobals()
  vi.useRealTimers()
})

describe('捲過去而且待得住', () => {
  it('版面每動一次就重捲一次', () => {
    // 這正是原文頁的情形：圖是 lazy 的，載進來就把命中處往下推
    const observer = fakeResizeObserver()
    const { container, el, scrolled } = target()

    keepInView(el, container)
    expect(scrolled).toHaveBeenCalledTimes(1)

    observer.resize()
    observer.resize()
    expect(scrolled).toHaveBeenCalledTimes(3)
  })

  it('時間到就收手，不要一直霸著捲軸', () => {
    vi.useFakeTimers()
    const observer = fakeResizeObserver()
    const { container, el, scrolled } = target()

    keepInView(el, container, 1000)
    vi.advanceTimersByTime(1000)

    observer.resize()
    expect(scrolled).toHaveBeenCalledTimes(1)
  })

  it('使用者自己動捲軸就立刻讓開', () => {
    const observer = fakeResizeObserver()
    const { container, el, scrolled } = target()

    keepInView(el, container)
    window.dispatchEvent(new Event('wheel'))

    observer.resize()
    expect(scrolled).toHaveBeenCalledTimes(1)
  })

  it('回傳的函式收得掉觀察', () => {
    const observer = fakeResizeObserver()
    const { container, el } = target()

    keepInView(el, container)()

    expect(observer.watching).toBe(0)
  })
})

describe('照 id 找指名的那一筆', () => {
  function rows(...ids: string[]) {
    const container = document.createElement('tbody')
    for (const id of ids) {
      const tr = document.createElement('tr')
      tr.id = id
      container.append(tr)
    }

    return container
  }

  it('找得到中文名字，而且不用先掛進文件', () => {
    const container = rows('細斟北斗劍法', '摘星手')

    expect(findAnchor(container, '摘星手')).toBe(container.lastElementChild)
  })

  it('拼不成選擇器的名字也找得到', () => {
    // 數字開頭、帶 #：直接拼成 `#${id}` 丟給 querySelector 會丟例外
    const container = rows('3號', '鬼手#2')

    expect(findAnchor(container, '3號')).toBe(container.firstElementChild)
    expect(findAnchor(container, '鬼手#2')).toBe(container.lastElementChild)
  })

  it('沒有這一筆就回 null，不亂指別人', () => {
    expect(findAnchor(rows('摘星手'), '摘星')).toBeNull()
  })
})
