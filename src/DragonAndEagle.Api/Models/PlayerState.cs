namespace DragonAndEagle.Api.Models;

/// <summary>
/// 玩家當下的進度。所有規則判斷的輸入。
/// </summary>
/// <remarks>
/// <see cref="Stats"/> 刻意不拆成具名欄位：遊戲的屬性有五維、七項武學數值、道德、悟性、
/// 等級十幾項，且仍在改版。用字典存的代價是失去編譯期檢查，換來的是攻略資料新增一個
/// 屬性時完全不用動 C#。
/// <para>
/// 沒填的屬性和填 0 是兩回事——玩家是逐步把數值補進來的。查不到的屬性回
/// <see langword="null"/> 而不是 0，否則「悟性≤5」在玩家還沒填悟性時會被誤判成已達成。
/// </para>
/// </remarks>
public sealed record PlayerState
{
    /// <summary>第幾周目。第一周目有大量內容拿不到，攻略卻是照全收集寫的。</summary>
    public int Playthrough { get; init; } = 1;

    /// <summary>出身。決定哪些專屬武功看得到。</summary>
    public string? Origin { get; init; }

    /// <summary>已選定的路線，例如「江湖線」「破廟線」。互斥路線的事件會被濾掉。</summary>
    public IReadOnlySet<string> Routes { get; init; } = new HashSet<string>();

    /// <summary>屬性數值，key 為「道德」「悟性」「輕功」「劍法」等。</summary>
    public IReadOnlyDictionary<string, int> Stats { get; init; } = new Dictionary<string, int>();

    /// <summary>已完成事件的 id。</summary>
    public IReadOnlySet<string> CompletedEventIds { get; init; } = new HashSet<string>();

    /// <summary>
    /// 玩家在分歧上選到的結果，例如「木晚風告白」「大黃狗歸隊」。值就是選項的 <c>unlocks</c>。
    /// </summary>
    /// <remarks>
    /// 為什麼不從 <see cref="CompletedEventIds"/> 推：一個決策事件的兩個選項是同一則事件，
    /// 勾了只代表「做過了」，不知道當初選的是哪一個。而有些後果（南婆那題選冷漠換木妹子告白）
    /// 要隔三篇才看得出差別，正是最需要站幫忙記著的那種。
    /// <para>
    /// 目前只餵道德檢查點的變體，不參與事件過濾——那是 <see cref="Routes"/> 的工作。
    /// </para>
    /// </remarks>
    public IReadOnlySet<string> Unlocks { get; init; } = new HashSet<string>();

    public bool IsFirstPlaythrough => Playthrough <= 1;

    /// <summary>取得屬性值；玩家尚未填寫時回 <see langword="null"/>。</summary>
    public int? StatOrNull(string name) => Stats.TryGetValue(name, out var value) ? value : null;

    public int? Morality => StatOrNull(StatNames.Morality);
}
