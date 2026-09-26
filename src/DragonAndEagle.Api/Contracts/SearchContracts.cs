using DragonAndEagle.Api.Rules;

namespace DragonAndEagle.Api.Contracts;

/// <summary>
/// 一次搜尋的結果：原文、配裝、武學、隊友各一袋。
/// </summary>
/// <remarks>
/// 配裝、武學與隊友都用現成的 <see cref="LoadoutEntry"/>／<see cref="WuxueRow"/>／<see cref="CompanionRow"/>
/// （整則送出去，前端已經會畫它們，同一件東西不要有兩種樣子）。搜尋一次只回命中的那幾筆，最壞的查詢字
/// 也不到全站的一成，所以不像 <see cref="PlanResponse"/> 那樣得為了體積只回 id。
/// <para>
/// <see cref="Query"/> 原樣回送：零命中時要說得出「搜的是什麼」，只給一句「找不到」
/// 幫不上忙。
/// </para>
/// </remarks>
public sealed record SearchResponse(
    string Query,
    IReadOnlyList<ArticleHit> Articles,
    IReadOnlyList<LoadoutEntry> Loadout,
    IReadOnlyList<WuxueRow> Wuxue,
    IReadOnlyList<CompanionRow> Companions);
