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

    /// <summary>
    /// 配裝建議：該學什麼、該穿什麼、什麼時候換掉。
    /// </summary>
    /// <remarks>
    /// 沒有跟著上面三個一起做成建構子參數，是因為它是後來才加的第四份資料，而多數測試
    /// 只在乎事件——逼每個測試都多寫一個 <c>[]</c> 只是雜訊。真正的載入路徑一定會填。
    /// </remarks>
    public IReadOnlyList<LoadoutItem> Loadout { get; init; } = [];

    /// <summary>依攻略建議的執行順序排好的事件。</summary>
    public IReadOnlyList<GuideEvent> InOrder => field ??= [.. Events.OrderBy(e => e.Order)];

    public GuideEvent? FindEvent(string id) => Events.FirstOrDefault(e => e.Id == id);
}
