using DragonAndEagle.Api.Models;
using DragonAndEagle.Api.Rules;

namespace DragonAndEagle.Api.Data;

/// <summary>攻略資料有問題時丟這個，訊息裡直接寫出是哪一筆、哪一欄。</summary>
public sealed class GuideDataException(IReadOnlyList<string> problems)
    : Exception($"攻略資料有 {problems.Count} 個問題：{Environment.NewLine}"
        + string.Join(Environment.NewLine, problems.Select(p => $"  ・{p}")))
{
    public IReadOnlyList<string> Problems { get; } = problems;
}

/// <summary>
/// 檢查手寫的攻略資料。
/// </summary>
/// <remarks>
/// 這份資料是人照著 22 篇原文一條一條謄的，錯字與漏字是常態而不是例外。與其等到某個
/// 玩家剛好點到那一筆才炸在 <see cref="Requirement.Parse"/>，不如啟動時就全部掃一遍，
/// 一次把所有問題列出來——謄寫的人才好一起改完。
/// </remarks>
public static class GuideDataValidator
{
    /// <summary>回傳所有問題；沒問題時回空清單。</summary>
    /// <param name="imageRoot">
    /// 圖片根目錄（wwwroot）。給了就順便檢查每張圖真的在硬碟上——圖片路徑是最容易謄錯的一欄。
    /// </param>
    public static IReadOnlyList<string> Validate(GuideDataset dataset, string? imageRoot = null)
    {
        List<string> problems = [];

        ValidateEvents(dataset.Events, imageRoot, problems);
        ValidateCheckpoints(dataset.MoralityCheckpoints, problems);

        return problems;
    }

    /// <summary>有問題就丟 <see cref="GuideDataException"/>。</summary>
    public static GuideDataset EnsureValid(GuideDataset dataset, string? imageRoot = null)
    {
        var problems = Validate(dataset, imageRoot);
        return problems.Count == 0 ? dataset : throw new GuideDataException(problems);
    }

    private static void ValidateEvents(
        IReadOnlyList<GuideEvent> events, string? imageRoot, List<string> problems)
    {
        foreach (var duplicate in Duplicates(events.Select(e => e.Id)))
        {
            problems.Add($"事件 id「{duplicate}」重複了");
        }

        // 順序撞號會讓「接下來該做什麼」的排序變成不穩定的，同一份資料每次算出來的順序可能不同
        foreach (var duplicate in Duplicates(events.Select(e => e.Order)))
        {
            var ids = string.Join("、", events.Where(e => e.Order == duplicate).Select(e => e.Id));
            problems.Add($"順序 {duplicate} 被 {ids} 共用，排序會不穩定");
        }

        foreach (var e in events)
        {
            if (string.IsNullOrWhiteSpace(e.Id)) problems.Add($"有一筆事件（標題「{e.Title}」）沒有 id");

            foreach (var requirement in e.Requires)
            {
                if (!Requirement.TryParse(requirement, out _))
                {
                    problems.Add($"事件「{e.Id}」的條件「{requirement}」看不懂，格式應為「屬性≥數值」，例如「輕功≥30」");
                }
            }

            // 推薦選項有兩個以上時，前端沒辦法決定要把哪一個標成建議做法
            var recommended = e.Choices.Count(c => c.Recommended);
            if (recommended > 1)
            {
                problems.Add($"事件「{e.Id}」有 {recommended} 個推薦選項，只能有一個");
            }

            if (imageRoot is null) continue;

            foreach (var image in e.Images)
            {
                var path = Path.Combine(imageRoot, image.Replace('/', Path.DirectorySeparatorChar));
                if (!File.Exists(path)) problems.Add($"事件「{e.Id}」的圖片「{image}」不存在");
            }
        }
    }

    private static void ValidateCheckpoints(
        IReadOnlyList<MoralityCheckpoint> checkpoints, List<string> problems)
    {
        foreach (var duplicate in Duplicates(checkpoints.Select(c => c.Id)))
        {
            problems.Add($"道德檢查點 id「{duplicate}」重複了");
        }

        foreach (var c in checkpoints)
        {
            if (!Requirement.TryParse(c.Target, out var target))
            {
                problems.Add($"道德檢查點「{c.Id}」的目標「{c.Target}」看不懂，格式應為「道德≥數值」");
                continue;
            }

            // MoralityTimeline 只會拿玩家的道德去比，寫成別的屬性等於這個檢查點永遠不會成立
            if (target.Stat != StatNames.Morality)
            {
                problems.Add($"道德檢查點「{c.Id}」的目標寫成「{c.Target}」，但道德時間軸只能針對「{StatNames.Morality}」");
            }
        }
    }

    private static IEnumerable<T> Duplicates<T>(IEnumerable<T> values)
        => values.GroupBy(v => v).Where(g => g.Count() > 1).Select(g => g.Key);
}
