/**
 * 把已經渲染好的正文裡命中的字包成 `<mark class="hit">`，回傳第一個供捲動。
 *
 * 走 DOM 的文字節點，不是對 HTML 字串做取代——字串取代會咬進標籤屬性裡，搜「img」
 * 就會把 `<img src="img/04/016.jpg">` 打爛成半個標籤。走文字節點結構上不可能出錯。
 *
 * 比對用 `toLowerCase()` 對兩邊，跟後端的 `OrdinalIgnoreCase` 是同一個意思：英數的
 * 大小寫吃得到，中文不做任何正規化。
 */
export function highlight(root: HTMLElement, query: string): HTMLElement | null {
  const needle = query.trim().toLowerCase()
  if (!needle) return null

  // 先蒐集再改：邊走邊換節點會讓 TreeWalker 走在被自己改掉的樹上
  const texts: Text[] = []
  const walker = document.createTreeWalker(root, NodeFilter.SHOW_TEXT)

  for (let node = walker.nextNode(); node; node = walker.nextNode()) {
    if (node.nodeValue?.toLowerCase().includes(needle)) texts.push(node as Text)
  }

  let first: HTMLElement | null = null

  for (const text of texts) {
    const value = text.nodeValue!
    const pieces = document.createDocumentFragment()
    let cursor = 0

    for (
      let at = value.toLowerCase().indexOf(needle);
      at !== -1;
      at = value.toLowerCase().indexOf(needle, cursor)
    ) {
      pieces.append(value.slice(cursor, at))

      const mark = document.createElement('mark')
      mark.className = 'hit'
      mark.textContent = value.slice(at, at + needle.length)
      pieces.append(mark)

      first ??= mark
      cursor = at + needle.length
    }

    pieces.append(value.slice(cursor))
    text.replaceWith(pieces)
  }

  return first
}

/** 一段文字切開之後的片段：是不是命中的那一段。 */
export interface TextPart {
  text: string
  hit: boolean
}

/**
 * 把一段文字切成「命中／不是命中」的片段。
 *
 * 配裝表那份清單是 Vue 畫的，而且一改篩選就重畫，所以不能像原文頁那樣直接動 DOM——
 * 自己塞進去的 `<mark>` 會跟 Vue 的 diff 打架。改成回片段，讓模板宣告式地畫，
 * 順帶連 HTML 跳脫都不必處理。
 */
export function segment(text: string, query: string): TextPart[] {
  const needle = query.trim()
  if (!needle) return [{ text, hit: false }]

  const parts: TextPart[] = []
  const haystack = text.toLowerCase()
  const target = needle.toLowerCase()
  let cursor = 0

  for (let at = haystack.indexOf(target); at !== -1; at = haystack.indexOf(target, cursor)) {
    if (at > cursor) parts.push({ text: text.slice(cursor, at), hit: false })
    parts.push({ text: text.slice(at, at + needle.length), hit: true })
    cursor = at + needle.length
  }

  if (cursor < text.length) parts.push({ text: text.slice(cursor), hit: false })

  return parts
}
