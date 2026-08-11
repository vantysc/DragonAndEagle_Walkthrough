using DragonAndEagle.Api.Models;

namespace DragonAndEagle.Api.Rules;

/// <summary>玩家目前推進到哪裡。由已完成事件推得，不必額外要玩家輸入。</summary>
public sealed record ProgressPosition(int Order, string Region)
{
    public static readonly ProgressPosition Start = new(0, "");
}

/// <summary>錯過風險報告。</summary>
public sealed record MissableReport(
    /// <summary>已經走過頭、但還沒做的錯過型事件。</summary>
    IReadOnlyList<GuideEvent> Overdue,
    /// <summary>還在目前地區、離開前該清掉的錯過型事件。</summary>
    IReadOnlyList<GuideEvent> PendingInRegion);

/// <summary>
/// 找出錯過就沒了、卻還沒做的事件。
/// </summary>
/// <remarks>
/// 這是整份攻略最會害人重開檔的部分：很多收集品在劇情推進後就永久消失。
/// </remarks>
public sealed class MissableDetector
{
    /// <summary>以已完成事件中順序最大的那個，當作玩家目前的位置。</summary>
    public ProgressPosition Locate(IEnumerable<GuideEvent> events, PlayerState state)
    {
        var furthest = events
            .Where(e => state.CompletedEventIds.Contains(e.Id))
            .MaxBy(e => e.Order);

        return furthest is null ? ProgressPosition.Start : new ProgressPosition(furthest.Order, furthest.Region);
    }

    public MissableReport Detect(IEnumerable<GuideEvent> events, PlayerState state)
    {
        var all = events as IReadOnlyList<GuideEvent> ?? [.. events];
        var position = Locate(all, state);

        // 還沒完成任何事件時無從定位，硬猜「目前在第一個地區」會誤報
        if (position == ProgressPosition.Start)
        {
            return new MissableReport([], []);
        }

        var undoneMissables = all
            .Where(e => e.Missable && !state.CompletedEventIds.Contains(e.Id))
            .OrderBy(e => e.Order)
            .ToList();

        return new MissableReport(
            Overdue: [.. undoneMissables.Where(e => e.Order < position.Order)],
            PendingInRegion: [.. undoneMissables.Where(e => e.Order >= position.Order && e.Region == position.Region)]);
    }
}
