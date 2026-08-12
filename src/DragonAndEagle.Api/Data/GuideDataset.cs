using DragonAndEagle.Api.Models;
using DragonAndEagle.Api.Rules;

namespace DragonAndEagle.Api.Data;

/// <summary>
/// 整份攻略資料。啟動時讀進來就不再變動。
/// </summary>
/// <remarks>
/// 攻略資料是唯讀的外部 JSON，玩家進度才進 SQLite。兩者的生命週期完全不同：
/// 前者跟著版本一起發布，後者每個玩家一份。
/// </remarks>
public sealed record GuideDataset(
    IReadOnlyList<GuideEvent> Events,
    IReadOnlyList<MoralityCheckpoint> MoralityCheckpoints,
    GuideVocabulary Vocabulary)
{
    public static readonly GuideDataset Empty = new([], [], GuideVocabulary.Empty);

    /// <summary>依攻略建議的執行順序排好的事件。</summary>
    public IReadOnlyList<GuideEvent> InOrder => field ??= [.. Events.OrderBy(e => e.Order)];

    public GuideEvent? FindEvent(string id) => Events.FirstOrDefault(e => e.Id == id);
}
