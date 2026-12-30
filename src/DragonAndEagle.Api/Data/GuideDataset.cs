using DragonAndEagle.Api.Models;
using DragonAndEagle.Api.Rules;

namespace DragonAndEagle.Api.Data;

/// <summary>
/// 整份攻略資料。啟動時讀進來就不再變動。
/// </summary>
/// <remarks>
/// 攻略資料是唯讀的外部 JSON，玩家進度只存在瀏覽器的 localStorage。兩者的生命週期完全不同：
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

    /// <summary>
    /// 武學圖鑑：全部 375 部，含遊戲裡拿不到的那 26 部。
    /// </summary>
    /// <remarks>
    /// 跟 <see cref="Loadout"/> 分開是刻意的——配裝是終局策展清單，圖鑑是查得到每一部的
    /// 全集，兩者回答的問題不同。走 init 屬性的理由同上：多數測試不在乎它。
    /// </remarks>
    public IReadOnlyList<WuxueEntry> Wuxue { get; init; } = [];

    /// <summary>
    /// 隊友名冊：TapTap〈隊友篇〉15 張表的 100 名，含招不到與圖鑑外的。
    /// </summary>
    /// <remarks>
    /// 走 init 屬性的理由同上：多數測試不在乎它。
    /// </remarks>
    public IReadOnlyList<CompanionEntry> Companions { get; init; } = [];

    /// <summary>依攻略建議的執行順序排好的事件。</summary>
    public IReadOnlyList<GuideEvent> InOrder => field ??= [.. Events.OrderBy(e => e.Order)];

    public GuideEvent? FindEvent(string id) => Events.FirstOrDefault(e => e.Id == id);
}
