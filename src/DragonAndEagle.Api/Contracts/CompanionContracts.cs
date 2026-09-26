using DragonAndEagle.Api.Models;
using DragonAndEagle.Api.Rules;

namespace DragonAndEagle.Api.Contracts;

/// <summary>
/// 隊友列表上的一列：原表那一列，加上入隊事件與推薦出處解析好的樣子。
/// </summary>
/// <remarks>
/// 列表要畫「對應事件：「標題」・第 N 篇」的連結，也要判斷已招募，兩件事都得知道那個 unlock
/// 落在哪一則事件上。在這裡解析一次，前端就不必為了一百名隊友去抓整包事件回來自己對。
/// </remarks>
/// <param name="Entry">原表那一列，一欄不漏；圖示路徑在 <see cref="CompanionEntry.Portrait"/>。</param>
/// <param name="Joins">
/// 入隊或歸隊的 unlock 各落在哪一則事件上。空的代表這個人的入隊對不上任何事件——列表上
/// 永遠算不出已招募，「只看還沒招募的」也藏不掉這個人。
/// </param>
/// <param name="Recommend">站上攻略明講好用的那一句，解析出事件標題與篇號；沒講過就是 null。</param>
public sealed record CompanionRow(
    CompanionEntry Entry,
    IReadOnlyList<CompanionJoin> Joins,
    CompanionSource? Recommend);
