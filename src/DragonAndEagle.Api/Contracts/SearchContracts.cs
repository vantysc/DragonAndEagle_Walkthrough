using DragonAndEagle.Api.Models;
using DragonAndEagle.Api.Rules;

namespace DragonAndEagle.Api.Contracts;

/// <summary>
/// 一次搜尋的結果：事件、配裝、原文各一袋。
/// </summary>
/// <remarks>
/// 這裡的事件是整則送出去，不像 <see cref="PlanResponse"/> 那樣只回 id。理由是搜尋
/// 一次只回命中的那幾筆（最壞的查詢字也不到全站的一成），而 <c>/plan</c> 是整包八百多件
/// 各重複四次——兩邊的取捨不一樣。配裝用現成的 <see cref="LoadoutEntry"/>，前端已經會畫它。
/// <para>
/// <see cref="Query"/> 原樣回送：零命中時要說得出「搜的是什麼」，只給一句「找不到」
/// 幫不上忙。
/// </para>
/// </remarks>
public sealed record SearchResponse(
    string Query,
    IReadOnlyList<ArticleHit> Articles,
    IReadOnlyList<GuideEvent> Events,
    IReadOnlyList<LoadoutEntry> Loadout);
