import { afterEach, describe, expect, it, vi } from 'vitest'
import { keepInView } from './keepInView'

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
