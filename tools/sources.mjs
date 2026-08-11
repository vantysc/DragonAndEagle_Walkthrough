// 22 篇攻略的來源定義。
//
// 第 0 篇與 16–21 篇使用者直接提供知乎連結；1–15 篇提供的是 bilibili。
// bilibili 版會掉圖與表格（實測第 1 篇少 26 張圖與整張特性表），
// 因此 1–15 篇會先抓 bilibili、從內文抽出作者自己貼的知乎鏡像連結，改用知乎版。

export const BILIBILI_OPUS = {
  1: '992082890737057800',
  2: '992101002620436544',
  3: '992153113437667334',
  4: '992467891597082632',
  5: '993214137863503878',
  6: '993578930929664006',
  7: '993940790510092288',
  8: '994310574291550214',
  9: '994684206438154264',
  10: '995064903727317016',
  11: '995804694629580801',
  12: '996158329340297220',
  13: '996541049582125059',
  14: '996997574554550280',
  15: '997664849273028631',
};

// 使用者直接提供的知乎連結
export const ZHIHU_DIRECT = {
  0: 'https://zhuanlan.zhihu.com/p/3068090655',
  16: 'https://zhuanlan.zhihu.com/p/6153202891',
  17: 'https://zhuanlan.zhihu.com/p/6653855695',
  18: 'https://zhuanlan.zhihu.com/p/6796565558',
  19: 'https://zhuanlan.zhihu.com/p/7041176412',
  20: 'https://zhuanlan.zhihu.com/p/8152756922',
  21: 'https://zhuanlan.zhihu.com/p/9069364089',
};

export const ARTICLE_IDS = Array.from({ length: 22 }, (_, i) => i);

export const pad = (n) => String(n).padStart(2, '0');

export function bilibiliUrl(id) {
  const opus = BILIBILI_OPUS[id];
  return opus ? `https://www.bilibili.com/opus/${opus}` : null;
}
