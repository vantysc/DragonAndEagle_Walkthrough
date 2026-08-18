# 龍與鷹 攻略站

《龍與鷹》22 篇圖文攻略的結構化版本。原文是一長串線性流水帳，這個站把它拆成一件一件的
事件，讓你能填入自己的進度與屬性，然後回答三個原文回答不了的問題：

- **接下來該做什麼？** —— 依你目前的位置與屬性排出待辦。
- **這個選項會鎖掉什麼？** —— 不可逆的岔路事先講清楚，而不是走過才發現。
- **這周目該帶什麼？** —— 拿得到的心法、武功、裝備、特性、食譜，各自從哪一件事來。

**線上版：** <https://dae-walkthrough-eyhjb3cyh7h9gcgf.eastasia-01.azurewebsites.net>

## 頁面

| 路徑 | 做什麼 |
|---|---|
| `/` | 22 篇的目錄 |
| `/plan` | 主頁面。填進度與屬性，得到分段的待辦、錯過就沒了的警告、道德時間軸、當下的配裝建議 |
| `/loadout` | 全部可取得物的總表，依心法／武功／裝備／特性／食譜分類，每一件都指回它的來源事件 |
| `/articles/:n` | 原文對照頁，22 篇全文加 1,121 張截圖 |

## 資料

攻略內容是**手工謄寫**的結構化資料，不是自動抽取——原文的「從箭頭下方繞道到左下樹林」
這種細節沒有固定格式，只能一句一句讀過來標。

```
src/DragonAndEagle.Api/Data/
  events/00.json … 14.json   718 件事件，一篇一個檔
  loadout.json               186 件可取得物
  morality.json               38 個道德檢查點
  vocabulary.json             路線名與出身名的字彙表
sources/tc/                  22 篇繁體原文
src/DragonAndEagle.Api/wwwroot/img/   1,121 張截圖
```

一件事件長這樣：

```json
{
  "id": "a14-25",
  "article": 14,
  "region": "中原",
  "location": "金烏王府",
  "title": "直接去師兄房間觸發武道會，就是破廟線結局",
  "kind": "決策",
  "order": 7090,
  "missable": true,
  "warning": "破廟線是去晚了的結局，而且剛收的黑白劍神會離隊。",
  "choices": [
    { "text": "先不觸發，等門派線做完再讀檔回來", "recommended": true,
      "unlocks": ["黑白劍神留隊"] },
    { "text": "現在就進師兄房間，走破廟線",
      "route": "破廟線", "locks": ["黑白劍神留隊"] }
  ],
  "images": ["img/14/029.jpg", "img/14/030.jpg"]
}
```

幾個刻意的設計：

- **`missable` 蓋過一切。** 錯過就沒了的事，不管分到哪一類都會顯示。這是全站最重要的旗標。
- **`kind` 是必填。** 718 件裡有一半是「往左撿垃圾」這種純步驟；不分級的話待辦會變成工作
  清單，真正的抉擇被淹掉。沒標的話啟動時就報錯，不給預設值是刻意的。
- **選項的後果拆成三個欄位。** `route`（走哪條線）、`locksEvents`（做不到的其他事件，寫
  id）、`unlocks`／`locks`（拿得到與拿不到的東西）。混在一起寫的話沒有任何程式讀得懂。
- **條件用字串寫**（`"requires": ["輕功≥30", "等級≥80"]`），跟原文的寫法一模一樣，人工
  謄寫時抄錯的機會最低。屬性名是自由字串，加一個新的不必改任何程式。

`GuideDataValidator` 在**應用程式啟動時**檢查全部資料：重複的 id、斷掉的 `fromEvent`、漏標的
`kind`、對不上任何 `unlocks` 的 `locks`、字彙表裡沒有的路線名、不存在的圖片路徑，全部一次
列出來然後拒絕啟動。CI 也會跑，所以錯字進不了正式站。

## 進度

| 階段 | 範圍 | 狀態 |
|---|---|---|
| 第 0–14 篇 | 序章、荊襄、江東、江南篇收尾、中原篇主線到結局 | ✅ 完成 |
| 第 15–21 篇 | 11 條互斥路線（全真、東書、少林寺、小江東、衡山、北孤、西博、金烏、羽衣、江湖、破廟） | 進行中 |
| 全站搜尋 `/search` | 原文＋事件＋配裝的關鍵字搜尋 | 未開始 |

`/loadout` 的終局配裝表要等 11 條路線都謄完才會是完整的——頁面上目前還掛著這個告示。

## 技術

- **後端** ASP.NET Core 10 Minimal API（C# 14）。`Rules/` 是純函式的規則層，`Contracts/` 是
  回應型別，依賴方向是 `Contracts → Rules`。
- **前端** Vue 3.5 + TypeScript + Vite + vue-router + pinia。build 輸出直接落到 API 的
  `wwwroot/`，正式站是單一個 App Service，沒有分開的前端主機。
- **測試** NUnit（`WebApplicationFactory`，223 個）+ vitest（80 個）。
- **部署** push 到 `main` → GitHub Actions 跑完兩套測試 → Azure App Service（F1 免費方案，
  用 OIDC 同盟認證，不放長期密碼）。F1 沒有 Always On，第一次開站的冷啟動要幾十秒，正常。

## 開發

```bash
dotnet test DragonAndEagle.slnx           # 後端＋資料驗證
dotnet run --project src/DragonAndEagle.Api

npm ci --prefix src/DragonAndEagle.Web
npm run test --prefix src/DragonAndEagle.Web
npm run build --prefix src/DragonAndEagle.Web   # 輸出到 API 的 wwwroot
```

前端開發時 `npm run dev --prefix src/DragonAndEagle.Web` 會 proxy `/api` 到本機後端，兩邊要
同時開著。

## API

| 端點 | 回什麼 |
|---|---|
| `POST /api/plan` | **核心端點。**收玩家狀態（出身、路線、屬性、做完的事件 id），回待辦、延後項、排除項、錯過警告、道德時間軸、配裝建議 |
| `GET /api/events` `GET /api/events/{id}` | 全部事件／單一事件 |
| `GET /api/loadout` | 可取得物總表 |
| `GET /api/morality` | 道德檢查點 |
| `GET /api/vocabulary` | 路線名與出身名 |
| `GET /api/articles` `GET /api/articles/{n}` | 原文摘要／單篇全文 |

## 來源

攻略原文出自 B 站作者的 22 篇圖文攻略，`sources/raw/` 是原始抓取的內容，`sources/tc/` 是
整理過的繁體版本。這個站是把它結構化，內容的功勞是原作者的。
