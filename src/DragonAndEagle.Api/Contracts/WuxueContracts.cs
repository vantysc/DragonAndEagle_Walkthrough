using DragonAndEagle.Api.Models;

namespace DragonAndEagle.Api.Contracts;

/// <summary>
/// 圖鑑上的一列：武學本身，加上前端不必自己再算一次的那幾樣。
/// </summary>
/// <remarks>
/// 【條件】在後端就拆成兩堆：解析得出來的進 <paramref name="Stats"/>，前端拿去跟存檔比對
/// 就答得出「目前可學」；解析不出來的原文照登進 <paramref name="Notes"/>，畫在同一排
/// 膠囊裡但不參與計算。這樣前端不必再寫一份 <see cref="Requirement"/> 剖析器——
/// <c>api/plan.ts</c> 已經有 <c>{stat, operator, value}</c> 的型別鏡像了。
/// </remarks>
/// <param name="Entry">原表那一列，一欄不漏。</param>
/// <param name="Stats">【條件】裡解析得出來的數值門檻。</param>
/// <param name="Notes">【條件】裡沒有數值的前提，例如「特性·佛家根基」，原文照登。</param>
/// <param name="Recommended">
/// id 出現在 <c>loadout.json</c>——攻略推薦帶的那些。反過來沒有這個標不代表「不推薦」，
/// 配裝表只是一份終局策展清單，不是對每一部武學的評價。
/// </param>
public sealed record WuxueRow(
    WuxueEntry Entry,
    IReadOnlyList<Requirement> Stats,
    IReadOnlyList<string> Notes,
    bool Recommended);
