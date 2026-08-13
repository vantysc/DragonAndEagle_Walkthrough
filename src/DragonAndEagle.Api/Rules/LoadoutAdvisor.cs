using DragonAndEagle.Api.Models;

namespace DragonAndEagle.Api.Rules;

/// <summary>配裝表上的一項，附上你拿到了沒、現在用不用得上。</summary>
public sealed record LoadoutAdvice(
    LoadoutItem Item,
    GuideEvent Source,
    RequirementOutcome Requirements,
    bool Obtained);

/// <summary>
/// 依目前進度挑出「現在該穿什麼、該學什麼」。
/// </summary>
/// <remarks>
/// 只列走到了的：來源事件排在目前位置之後的東西，玩家根本還沒看到，列出來只是劇透加雜訊。
/// 反過來，已經走過的就一定要列——攻略最容易吃虧的地方是「緞面狐皮襖現在道德 6 穿不了，
/// 先收著」這種，收著收著就忘了，等到道德升上去才發現窗口已經關了。
/// </remarks>
public sealed class LoadoutAdvisor(RequirementEvaluator requirements)
{
    /// <param name="availableEvents">
    /// 已經過周目／出身／路線過濾的事件。來源事件不在裡面就代表這周目拿不到，配裝也跟著不算數。
    /// </param>
    public IReadOnlyList<LoadoutAdvice> Advise(
        IEnumerable<LoadoutItem> loadout,
        IEnumerable<GuideEvent> availableEvents,
        PlayerState state,
        ProgressPosition position)
    {
        var reachable = availableEvents.ToDictionary(e => e.Id);

        List<LoadoutAdvice> advice = [];

        foreach (var item in loadout)
        {
            if (!MatchesRoute(item, state)) continue;
            if (!reachable.TryGetValue(item.FromEvent, out var source)) continue;
            if (source.Order > position.Order) continue;

            advice.Add(new LoadoutAdvice(
                item,
                source,
                requirements.Evaluate(item.Requires, state),
                Obtained: state.CompletedEventIds.Contains(item.FromEvent)));
        }

        // 最近才拿到的排最前面：那些正是還沒決定要不要換上的
        return [.. advice.OrderByDescending(a => a.Source.Order)];
    }

    /// <summary>路線還沒選定前不篩——跟 <see cref="RouteFilter"/> 同一個原則，寧可多列。</summary>
    private static bool MatchesRoute(LoadoutItem item, PlayerState state) =>
        item.Routes.Count == 0 || state.Routes.Count == 0 || item.Routes.Any(state.Routes.Contains);
}
