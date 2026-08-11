using DragonAndEagle.Api.Models;

namespace DragonAndEagle.Api.Rules;

public enum ExclusionReason
{
    /// <summary>要二周目以上才有。</summary>
    NewGamePlusOnly,

    /// <summary>限定其他出身。</summary>
    OriginMismatch,

    /// <summary>屬於玩家沒走的路線。</summary>
    RouteMismatch,
}

/// <summary>被排除的事件，附上原因說明——不是靜靜消失，而是標成「本周目拿不到」。</summary>
public sealed record ExcludedEvent(GuideEvent Event, ExclusionReason Reason, string Message);

/// <summary>過濾結果。留下的與被排除的都保留，前端兩邊都要顯示。</summary>
public sealed record FilterResult(
    IReadOnlyList<GuideEvent> Available,
    IReadOnlyList<ExcludedEvent> Excluded);

/// <summary>
/// 依周目與出身過濾事件。
/// </summary>
/// <remarks>
/// 原攻略是照「至少 5 個周目全收集」寫的，直接照抄會讓第一周目的玩家追著一堆這輩子
/// 這周目拿不到的東西跑。這個過濾器就是為了把那些內容標開。
/// </remarks>
public sealed class PlaythroughFilter
{
    public FilterResult Apply(IEnumerable<GuideEvent> events, PlayerState state)
    {
        List<GuideEvent> available = [];
        List<ExcludedEvent> excluded = [];

        foreach (var e in events)
        {
            var exclusion = Exclude(e, state);
            if (exclusion is null) available.Add(e);
            else excluded.Add(exclusion);
        }

        return new FilterResult(available, excluded);
    }

    private static ExcludedEvent? Exclude(GuideEvent e, PlayerState state)
    {
        // 周目先判：二周目限定的東西不管出身對不對，這周目就是拿不到
        if (e.RequiresNewGamePlus && state.IsFirstPlaythrough)
        {
            return new ExcludedEvent(e, ExclusionReason.NewGamePlusOnly, "需要二周目以上，本周目拿不到");
        }

        // 出身未填時不排除：寧可多列，也不要偷藏可能拿得到的內容
        if (e.OriginExclusive is { } origin && state.Origin is { } actual && origin != actual)
        {
            return new ExcludedEvent(e, ExclusionReason.OriginMismatch, $"限「{origin}」出身，你是「{actual}」");
        }

        return null;
    }
}

/// <summary>
/// 依已選路線過濾互斥事件（江湖線↔羽衣線、破廟線↔門派線、全真線↔東書線）。
/// </summary>
public sealed class RouteFilter
{
    public FilterResult Apply(IEnumerable<GuideEvent> events, PlayerState state)
    {
        // 路線多半玩到中期才分岔；還沒選定前不該把任何一邊藏起來
        if (state.Routes.Count == 0)
        {
            return new FilterResult([.. events], []);
        }

        List<GuideEvent> available = [];
        List<ExcludedEvent> excluded = [];

        foreach (var e in events)
        {
            if (e.Routes.Count == 0 || e.Routes.Any(state.Routes.Contains))
            {
                available.Add(e);
            }
            else
            {
                excluded.Add(new ExcludedEvent(
                    e,
                    ExclusionReason.RouteMismatch,
                    $"屬於{string.Join("／", e.Routes)}，你走的是{string.Join("／", state.Routes)}"));
            }
        }

        return new FilterResult(available, excluded);
    }
}
