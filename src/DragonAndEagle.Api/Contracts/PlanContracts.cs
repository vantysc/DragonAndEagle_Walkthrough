using DragonAndEagle.Api.Models;
using DragonAndEagle.Api.Rules;

namespace DragonAndEagle.Api.Contracts;

/// <summary>
/// 玩家進度的傳入格式。
/// </summary>
/// <remarks>
/// 沒有直接收 <see cref="PlayerState"/>：那邊用的是 <see cref="IReadOnlySet{T}"/>，
/// 而 System.Text.Json 反序列化不吃這個介面。順帶讓對外的欄位跟領域模型脫鉤，
/// 之後改內部表示法不會動到已經在用的前端。
/// </remarks>
public sealed record PlayerStateRequest
{
    public int Playthrough { get; init; } = 1;

    public string? Origin { get; init; }

    public List<string> Routes { get; init; } = [];

    /// <summary>屬性數值，key 為「道德」「悟性」「輕功」等。沒填的屬性就別放進來——填 0 是另一個意思。</summary>
    public Dictionary<string, int> Stats { get; init; } = [];

    public List<string> CompletedEventIds { get; init; } = [];

    /// <summary>分歧上選到的結果，值是選項的 <c>unlocks</c>，例如「木晚風告白」。</summary>
    public List<string> Unlocks { get; init; } = [];

    public PlayerState ToPlayerState() => new()
    {
        Playthrough = Playthrough,
        Origin = Origin,
        Routes = Routes.ToHashSet(),
        Stats = Stats,
        CompletedEventIds = CompletedEventIds.ToHashSet(),
        Unlocks = Unlocks.ToHashSet(),
    };
}

/// <summary>
/// 配裝表上的一列：項目本身，加上取得處那則事件叫什麼、在第幾篇。
/// </summary>
/// <remarks>
/// 沒有把整則 <see cref="GuideEvent"/> 送過去：<c>/loadout</c> 只需要「出自哪裡、
/// 連到哪一篇」，57 筆各夾一則完整事件（含整棵選項樹）會讓這支靜態端點肥好幾倍。
/// <see cref="Rules.LoadoutAdvice"/> 那邊給整則，是因為 <c>/plan</c> 本來就要畫事件卡。
/// </remarks>
public sealed record LoadoutEntry(LoadoutItem Item, string SourceTitle, int SourceArticle);

/// <summary>待辦清單上的一則事件：只給 id，加上它的條件過不過得了、該擺在哪一段。</summary>
public sealed record PlannedEventRef(
    string EventId,
    RequirementOutcome Requirements,
    PlanPlacement Placement);

/// <summary>被排除的事件，只給 id。原因與說明是算出來的，所以留在這裡。</summary>
public sealed record ExcludedEventRef(string EventId, ExclusionReason Reason, string Message);

/// <summary>錯過風險報告，兩袋都只給 id。</summary>
public sealed record MissableRefs(
    IReadOnlyList<string> Overdue,
    IReadOnlyList<string> PendingInRegion);

/// <summary>配裝建議：項目與來源都只給 id，剩下的是算出來的。</summary>
public sealed record LoadoutAdviceRef(
    string ItemId,
    string SourceEventId,
    RequirementOutcome Requirements,
    bool Obtained);

/// <summary>
/// 「我現在該做什麼」的完整答案。
/// </summary>
/// <remarks>
/// 被排除的事件也一起回傳。玩家最想知道的往往不是「還有什麼可以做」，而是
/// 「為什麼攻略寫的這個東西我這裡沒有」——靜靜濾掉只會讓人以為自己漏了。
/// <para>
/// 五袋都只回 id，不夾事件內容。同一則事件本來會在 <c>Upcoming</c>／<c>Missables</c>／
/// <c>Loadout</c> 裡各出現一份完整拷貝，第 15 篇謄完時整包已經 877 KB——而這支是 POST，
/// 每勾一件事就重來一次，快取不了。內容改走 <c>GET /api/events</c> 與 <c>/api/loadout</c>：
/// 那兩包整個部署期間不變，前端拿一次就夠，之後只吃 304。
/// </para>
/// </remarks>
public sealed record PlanResponse(
    ProgressPosition Position,
    IReadOnlyList<PlannedEventRef> Upcoming,
    IReadOnlyList<PlannedEventRef> Deferred,
    IReadOnlyList<ExcludedEventRef> Excluded,
    MissableRefs Missables,
    MoralityReport Morality,
    IReadOnlyList<LoadoutAdviceRef> Loadout);
