namespace DragonAndEagle.Api.Models;

/// <summary>
/// 事件中的一個選項，以及它造成的後果。
/// </summary>
/// <remarks>
/// 使用者的核心需求之一是「知道重要選項對於支線分支的影響」，所以選項不只記文字，
/// 還要記下它開啟與鎖死了什麼——遊戲裡多數岔路是不可逆的。
///
/// 「後果」有三種，各有各的欄位，不要混在一起寫：
/// <list type="bullet">
///   <item><see cref="Route"/>——這個選項決定走哪條路線。</item>
///   <item><see cref="LocksEvents"/>——選了就做不到的其他事件，寫事件 id。</item>
///   <item><see cref="Unlocks"/> / <see cref="Locks"/>——拿得到與拿不到的東西。</item>
/// </list>
/// 這三種原本全擠在 Unlocks/Locks 的自由字串裡，結果前兩種沒有任何程式讀得懂，
/// 錯字也沒人擋。
/// </remarks>
public sealed record GuideChoice
{
    public required string Text { get; init; }

    /// <summary>選了之後屬性的增減，例如 <c>{"道德": -1, "悟性": 1}</c>。</summary>
    public IReadOnlyDictionary<string, int> Effects { get; init; } = new Dictionary<string, int>();

    /// <summary>
    /// 選了這個就走上這條路線；<see langword="null"/> 代表這個選項與路線無關。
    /// </summary>
    /// <remarks>
    /// 路線名要出現在 <c>vocabulary.json</c> 裡，否則啟動時就會被擋下來。
    /// </remarks>
    public string? Route { get; init; }

    /// <summary>
    /// 選了這個之後就做不到的其他事件，寫事件 id。指到不存在的 id 會在啟動時被抓出來。
    /// </summary>
    public IReadOnlyList<string> LocksEvents { get; init; } = [];

    /// <summary>
    /// 這個選項拿得到的東西：隊友、武功、道具、特性。路線寫 <see cref="Route"/>，
    /// 事件互斥寫 <see cref="LocksEvents"/>，都不要寫在這裡。
    /// </summary>
    public IReadOnlyList<string> Unlocks { get; init; } = [];

    /// <summary>
    /// 這個選項因此拿不到的東西，用詞要跟某個選項的 <see cref="Unlocks"/> 對得起來——
    /// 對不上就是錯字，驗證器會擋。攻略最需要事先知道的就是這欄。
    /// </summary>
    public IReadOnlyList<string> Locks { get; init; } = [];

    /// <summary>攻略對這個選項的補充說明。</summary>
    public string? Note { get; init; }

    /// <summary>是否為攻略推薦的選項。</summary>
    public bool Recommended { get; init; }
}

/// <summary>
/// 這個事件對玩家的意義。決定它在待辦清單上的待遇。
/// </summary>
/// <remarks>
/// 第 0–5 篇就有 296 個事件，其中兩百多個是「往左撿垃圾」「坐船到江東」這種純步驟。
/// 全部平舖出來的結果是待辦看起來像工作清單而不是攻略——真正該注意的重大抉擇被淹掉了。
///
/// 這裡刻意用列舉而不是像路線名那樣放進 <c>vocabulary.json</c>：路線名是純資料，多一條
/// 不必改程式；但每個 kind 都對應一種顯示待遇，多一個值就一定要決定它怎麼顯示，用列舉
/// 才會在漏改的時候編不過。
/// </remarks>
public enum EventKind
{
    /// <summary>重大抉擇、路線分歧、不可逆的選擇。</summary>
    決策,

    /// <summary>拿得到東西：物品、招式、裝備、特性、隊友。</summary>
    取得,

    /// <summary>道德、悟性那類數值的窗口與增減。</summary>
    數值,

    /// <summary>「記住 XX 位置」、當下條件不夠、之後要回來的。</summary>
    回訪,

    /// <summary>人物建立階段的一次性設定，開始玩之後就不會再碰。</summary>
    開局,

    /// <summary>撿垃圾、走位、練級、雜買賣。做了有點好處，漏了不影響任何事。</summary>
    瑣事,
}

/// <summary>
/// 一個可執行的攻略事件。整站的最小單位。
/// </summary>
public sealed record GuideEvent
{
    public required string Id { get; init; }

    /// <summary>出自第幾篇，供「原文對照」頁跳轉。</summary>
    public int Article { get; init; }

    /// <summary>地區，例如「荊襄」「江東」。</summary>
    public string Region { get; init; } = "";

    /// <summary>地區內的地點，例如「襄陽城」。</summary>
    public string Location { get; init; } = "";

    public required string Title { get; init; }

    /// <summary>
    /// 這件事值不值得佔待辦的位置。
    /// </summary>
    /// <remarks>
    /// 型別是可空的，但**每一筆都必須填**，沒填在啟動時就會被驗證器擋下來。不給預設值是
    /// 刻意的：預設成會顯示的類型等於整個分級沒做，預設成藏起來則會把還沒標到的事件靜靜
    /// 吃掉——謄寫時漏標一筆，玩家就永遠看不到那件事。兩種都比啟動時直接報錯糟。
    /// </remarks>
    public EventKind? Kind { get; init; }

    /// <summary>攻略建議的執行順序。跨地區也單調遞增，方便排「接下來該做什麼」。</summary>
    public int Order { get; init; }

    /// <summary>執行條件，以 <see cref="Requirement"/> 的字串寫法列出，例如 <c>["輕功≥30"]</c>。</summary>
    public IReadOnlyList<string> Requires { get; init; } = [];

    public IReadOnlyList<GuideChoice> Choices { get; init; } = [];

    /// <summary>做完之後道德應該是多少，用來對照道德時間軸。</summary>
    public int? MoralityAfter { get; init; }

    /// <summary>紅字警告，例如「道德 4 或 5 時不要點這個官兵」。</summary>
    public string? Warning { get; init; }

    /// <summary>
    /// 攻略正文：怎麼走、拿什麼、為什麼。
    /// </summary>
    /// <remarks>
    /// <see cref="Title"/> 只夠當待辦清單的一行，真正有用的是原文那串「從箭頭下方繞道到左下樹林」。
    /// 這欄就是原文謄寫過來的敘述，不做結構化——那些細節本來就沒有固定格式。
    /// </remarks>
    public string? Note { get; init; }

    /// <summary>錯過就沒了。這是本站最重要的一個旗標。</summary>
    public bool Missable { get; init; }

    /// <summary>屬於哪些路線；空的代表不分路線都會遇到。</summary>
    public IReadOnlyList<string> Routes { get; init; } = [];

    /// <summary>需要二周目以上才拿得到。第一周目要標成「本周目拿不到」而不是列進待辦。</summary>
    public bool RequiresNewGamePlus { get; init; }

    /// <summary>限定出身才有；<see langword="null"/> 代表不限。</summary>
    public string? OriginExclusive { get; init; }

    /// <summary>本地圖片路徑，例如 <c>img/01/011.jpg</c>。</summary>
    public IReadOnlyList<string> Images { get; init; } = [];
}
