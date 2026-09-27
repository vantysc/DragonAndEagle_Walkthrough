/**
 * 捲到目標，並在版面還在動的時候一直重捲。
 *
 * 捲一次是不夠的：原文一篇有幾十張 `loading="lazy"` 的圖，而且原始檔沒有寬高可以填，
 * 第一次捲過去的當下它們全是 0 高；圖一張張載進來就把後面的內容往下推，剛剛對準的
 * 那個 `<mark>` 早就不在畫面上了。這正是「點搜尋結果跳過去卻落在別的地方」的成因。
 *
 * 所以盯著容器的高度：只要還在變就重捲，直到安靜下來、或使用者自己動了捲軸為止。
 * 重捲一律用瞬間捲動（不指定 `behavior`）——版面每動一次就要重來，平滑動畫只會互相打架。
 *
 * @returns 停止重捲的函式。元件收掉時要叫它，否則 observer 會活過那一頁。
 */
export function keepInView(target: Element, container: Element, settleMs = 4000): () => void {
  // jsdom 沒有 scrollIntoView，測試裡照呼叫會炸成 unhandled rejection
  const scroll = () => target.scrollIntoView?.({ block: 'start' })

  scroll()

  // 同樣是 jsdom 沒有的東西；沒有它就退回「只捲一次」，行為跟改動前一樣
  if (typeof ResizeObserver === 'undefined') return () => {}

  const observer = new ResizeObserver(() => scroll())
  observer.observe(container)

  const stop = () => {
    observer.disconnect()
    clearTimeout(timer)
    for (const event of ['wheel', 'touchstart', 'keydown']) {
      window.removeEventListener(event, stop)
    }
  }

  // 圖不會一直載下去，總有個收手的時候；使用者一動捲軸就立刻收手，不要跟人搶
  const timer = setTimeout(stop, settleMs)

  for (const event of ['wheel', 'touchstart', 'keydown']) {
    window.addEventListener(event, stop, { passive: true })
  }

  return stop
}

/**
 * 在容器裡找 id 剛好是 `id` 的那個元素。搜尋結果連過去時用 `#摘星手` 指名是哪一筆。
 *
 * 不拼成 `#${id}` 丟給 querySelector：id 是資料裡的名字，帶到標點或數字開頭就是不合法的
 * 選擇器，而 jsdom 沒有 `CSS.escape` 可以跳脫。也不用 `document.getElementById`——測試裡的
 * 元件沒有掛進文件，找不到。
 */
export function findAnchor(container: Element, id: string): Element | null {
  return Array.from(container.querySelectorAll('[id]')).find((el) => el.id === id) ?? null
}
