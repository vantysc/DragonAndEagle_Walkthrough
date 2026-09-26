using DragonAndEagle.Api.Data;
using DragonAndEagle.Api.Models;

namespace DragonAndEagle.Api.Rules;

/// <summary>隊友入隊或歸隊的一個 unlock，落在哪一則事件上。</summary>
/// <param name="Branch">
/// 那則事件有別的選項給不到它。前端靠這個決定怎麼認「已招募」：落在分歧上的，要看玩家在
/// 進度追蹤裡記下的選擇（<c>save.unlocks</c>）；每個選項都給得到的，勾了完成就等於拿到。
/// </param>
public sealed record CompanionJoin(string Unlock, string EventId, string EventTitle, int Article, bool Branch);

/// <summary>攻略推薦那句引文，連同它出自哪一則事件、在第幾篇。</summary>
public sealed record CompanionSource(string Quote, string EventId, string EventTitle, int Article);

/// <summary>
/// 把隊友名冊接回事件：入隊落在哪幾則、推薦出自哪一則。
/// </summary>
/// <remarks>
/// 名冊與事件是兩份各自謄寫的資料，唯一的接點是選項 <c>unlocks</c> 裡的字串。同一個 unlock
/// 出現在好幾則事件上時全部收進來——玩家走到的是哪一則，勾到的就是哪一則。
/// </remarks>
public sealed class CompanionCatalog(GuideDataset dataset)
{
    // 同一則事件的兩個選項給同一樣東西很常見（三選一裡兩條都能讓上官楠歸隊），
    // 先在事件內去重，不然那則事件會被列兩次
    private readonly ILookup<string, GuideEvent> _eventsByUnlock = dataset.InOrder
        .SelectMany(e => e.Choices.SelectMany(c => c.Unlocks).Distinct().Select(unlock => (Unlock: unlock, Event: e)))
        .ToLookup(x => x.Unlock, x => x.Event);

    public IReadOnlyList<CompanionJoin> JoinsOf(CompanionEntry companion) =>
    [
        .. companion.Joins.SelectMany(unlock => _eventsByUnlock[unlock].Select(e => new CompanionJoin(
            unlock,
            e.Id,
            e.Title,
            e.Article,
            Branch: !e.Choices.All(c => c.Unlocks.Contains(unlock))))),
    ];

    /// <summary>驗證器保證推薦指得到真的事件；指不到（沒過驗證的資料）就當沒有推薦。</summary>
    public CompanionSource? SourceOf(CompanionEntry companion) =>
        companion.Recommend is { } recommend && dataset.FindEvent(recommend.Event) is { } e
            ? new CompanionSource(recommend.Quote, e.Id, e.Title, e.Article)
            : null;
}
