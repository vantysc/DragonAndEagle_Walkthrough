using DragonAndEagle.Api.Rules;

namespace DragonAndEagle.Api.Contracts;

/// <summary>
/// 一次搜尋的結果：原文與配裝各一袋。
/// </summary>
/// <remarks>
/// 配裝用現成的 <see cref="LoadoutEntry"/>（整則送出去，前端已經會畫它）。搜尋一次
/// 只回命中的那幾筆，最壞的查詢字也不到全站的一成，所以不像 <see cref="PlanResponse"/>
/// 那樣得為了體積只回 id。
/// <para>
/// <see cref="Query"/> 原樣回送：零命中時要說得出「搜的是什麼」，只給一句「找不到」
/// 幫不上忙。
/// </para>
/// </remarks>
public sealed record SearchResponse(
    string Query,
    IReadOnlyList<ArticleHit> Articles,
    IReadOnlyList<LoadoutEntry> Loadout);
