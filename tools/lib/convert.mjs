// 簡→繁轉換與原文清理。抽成獨立模組是為了讓黃金檔測試能直接呼叫。

import * as OpenCC from 'opencc-js';

/**
 * 用 s2tw（逐字），不用 s2twp（詞彙）。
 * s2twp 會把大陸用詞換成台灣用詞，遊戲專名首當其衝——「軟件→軟體」沒問題，
 * 但它同樣會動到武功與人名，這是不能接受的風險。
 */
const base = OpenCC.Converter({ from: 'cn', to: 'tw' });

/**
 * 逐字轉換一定會出錯的地方，轉完之後再修回來。
 *
 * 每一條都是實際在這 22 篇裡出現、且被轉錯的字詞；不憑印象加條目，
 * 因為多一條規則就多一個把本來對的字改壞的機會。
 */
const FIXES = [
  // 「后」在頭銜裡不是「後」
  ['皇後', '皇后'],
  ['太後', '太后'],
  ['王後', '王后'],
  ['後宮', '后宮'],
  // 「主公」「公主」不受影響，但「皇後宮」這類疊加要先於單字修正處理
];

const fixup = OpenCC.CustomConverter(FIXES);

/** r.jina.ai 會在正文前加三行標頭。 */
const READER_PREAMBLE = /^Title:.*?\n\nURL Source:.*?\n\nMarkdown Content:\n/s;

/**
 * 知乎會把正文裡的名詞自動包成 zhida 搜尋連結，網址還帶著幾百字元的 JWT。
 * 這些連結佔了原始檔七成以上的體積，而且對攻略毫無意義，直接拆掉只留文字。
 */
export function stripZhidaLinks(markdown) {
  return markdown.replace(/\[([^\]]*)\]\(https:\/\/zhida\.zhihu\.com\/[^)]*\)/g, '$1');
}

/** 把圖片指向本地檔案；對照表查不到的（理論上不該有）原樣保留。 */
export function localiseImages(markdown, mapping) {
  return markdown.replace(
    /!\[([^\]]*)\]\((https?:\/\/[^)\s]+)\)/g,
    (whole, alt, url) => (mapping[url] ? `![${alt}](${mapping[url]})` : whole),
  );
}

export function stripReaderPreamble(markdown) {
  return markdown.replace(READER_PREAMBLE, '');
}

/** 簡體轉繁體（台灣正體），含專名修正。 */
export function toTraditional(text) {
  return fixup(base(text));
}

/** 清理 + 轉換的完整流程。 */
export function convertArticle(rawBody, imageMapping = {}) {
  let text = stripReaderPreamble(rawBody);
  text = stripZhidaLinks(text);
  text = localiseImages(text, imageMapping);
  return toTraditional(text);
}
