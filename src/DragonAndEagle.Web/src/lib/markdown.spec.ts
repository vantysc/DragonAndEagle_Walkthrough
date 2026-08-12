import { describe, expect, it } from 'vitest'
import { locationsOf, toHtml } from './markdown'

describe('toHtml', () => {
  it('把相對圖片路徑補成絕對路徑', () => {
    // 不補的話，在 /articles/1 底下會去要 /articles/img/01/001.jpg
    const html = toHtml('![Image 1](img/01/001.jpg)')

    expect(html).toContain('src="/img/01/001.jpg"')
    expect(html).not.toContain('src="img/')
  })

  it('圖片延後載入', () => {
    expect(toHtml('![Image 1](img/01/001.jpg)')).toContain('loading="lazy"')
  })

  it('波浪號開頭的地點變成跳得到的標題', () => {
    const html = toHtml('~襄陽城\n\n進城先找官兵')

    expect(html).toContain('<h2 id="loc-0">襄陽城</h2>')
    expect(html).not.toContain('~襄陽城')
  })

  it('同一個地點來回兩趟也拿到各自的 id', () => {
    const html = toHtml('~襄陽城\n\n先走一趟\n\n~襄陽城\n\n再回來')

    expect(html).toContain('id="loc-0"')
    expect(html).toContain('id="loc-1"')
  })

  it('本來就寫死的網址不動', () => {
    const html = toHtml('[知乎原文](https://zhuanlan.zhihu.com/p/3074159915)')

    expect(html).toContain('href="https://zhuanlan.zhihu.com/p/3074159915"')
  })
})

describe('locationsOf', () => {
  it('id 對得上 toHtml 產生的標題', () => {
    const body = '~破廟\n\n打完出來\n\n~襄陽城\n\n進城'

    const locations = locationsOf(body)
    const html = toHtml(body)

    expect(locations.map((l) => l.text)).toEqual(['破廟', '襄陽城'])
    for (const location of locations) {
      expect(html).toContain(`id="${location.id}"`)
    }
  })

  it('序章那種沒有地點標記的就是空的', () => {
    expect(locationsOf('這篇從頭到尾都在講出身怎麼選')).toEqual([])
  })
})
