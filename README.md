# 龍與鷹 Walkthrough

A walkthrough site for《大江湖之蒼龍與白鳥》. It turns 22 long-form guide articles into structured data, then answers: what to do next, which choices lock you out, and what to carry in this playthrough.

**Live:** <https://dae-walkthrough-eyhjb3cyh7h9gcgf.eastasia-01.azurewebsites.net>

## Features

| Route | Content |
|---|---|
| `/articles` | 原文 22 篇（含截圖） |
| `/plan` | Progress tracker：待辦、missable warnings、道德 timeline、loadout 建議 |
| `/wuxue` | 375 部武學 |
| `/companions` | 100 名隊友 |
| `/loadout` | 心法／武功／裝備／特性／食譜 |
| `/search` | Full-site search |

## Tech Stack

- **Backend:** ASP.NET Core Minimal API (.NET 11)
- **Frontend:** Vue 3 + TypeScript + Vite + Pinia
- **Data:** JSON files，沒有 database；玩家進度只存在 browser 的 localStorage
- **Testing:** NUnit + Vitest
- **CI/CD:** GitHub Actions → Azure App Service

## Development

```bash
npm ci --prefix src/DragonAndEagle.Web
npm run build --prefix src/DragonAndEagle.Web   # output 到 API 的 wwwroot
dotnet test DragonAndEagle.slnx
dotnet run --project src/DragonAndEagle.Api
```

`npm run dev --prefix src/DragonAndEagle.Web` 會把 `/api` proxy 到本機 backend，兩邊要同時開著。

## Credits

> 本站為非官方的 fan-made project。攻略原文與截圖來自 Bilibili／知乎上的原作者，武學與隊友資料整理自 TapTap（隊友篇：@臨崖攻略組）。內容與圖片的權利屬於原作者及遊戲開發商，本 repo 不另行授權。
