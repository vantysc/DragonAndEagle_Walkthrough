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

    public PlayerState ToPlayerState() => new()
    {
        Playthrough = Playthrough,
        Origin = Origin,
        Routes = Routes.ToHashSet(),
        Stats = Stats,
        CompletedEventIds = CompletedEventIds.ToHashSet(),
    };
}

/// <summary>待辦清單上的一則事件，附上它的條件目前過不過得了。</summary>
public sealed record PlannedEvent(GuideEvent Event, RequirementOutcome Requirements);

/// <summary>
/// 「我現在該做什麼」的完整答案。
/// </summary>
/// <remarks>
/// 被排除的事件也一起回傳。玩家最想知道的往往不是「還有什麼可以做」，而是
/// 「為什麼攻略寫的這個東西我這裡沒有」——靜靜濾掉只會讓人以為自己漏了。
/// </remarks>
public sealed record PlanResponse(
    ProgressPosition Position,
    IReadOnlyList<PlannedEvent> Upcoming,
    IReadOnlyList<ExcludedEvent> Excluded,
    MissableReport Missables,
    MoralityReport Morality);
