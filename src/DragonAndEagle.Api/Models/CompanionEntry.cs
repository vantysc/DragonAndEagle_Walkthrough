namespace DragonAndEagle.Api.Models;

/// <summary>【特性】的一項，例如「進退有道：擊殺敵人後額外移動1次」。</summary>
public sealed record CompanionTrait
{
    public required string Name { get; init; }

    public required string Effect { get; init; }
}

/// <summary>【武功】的一項，例如 <c>6★瀑雨落梨花</c>。</summary>
/// <remarks>
/// 名字照原表寫，不對齊武學圖鑑：NPC 的武功有一部分根本不在圖鑑裡（「害風劍法」），
/// 對得上的那些也有簡繁與字序的出入（「淒風悲秋瀟湘夜雨曲」對圖鑑的「淒風悲秋湘夜雨曲」）。
/// 所以不當 id 用，也不連到 <c>/wuxue</c>。
/// </remarks>
public sealed record CompanionSkill
{
    /// <summary>星級 1–10。原表沒寫就留空。</summary>
    public int? Stars { get; init; }

    public required string Name { get; init; }

    /// <summary>原表寫在括號裡的補充，例如「擊退」「收集神技！戰鬥中偷取敵人物品」。</summary>
    public string? Note { get; init; }
}

/// <summary>站上攻略明講這個隊友好用的那一句，連同出處。</summary>
public sealed record CompanionRecommend
{
    /// <summary>
    /// 逐字引文。
    /// </summary>
    /// <remarks>
    /// 啟動時會檢查它真的是那則事件標題或敘述裡的一段——改寫過的話，「攻略推薦」就變成
    /// 謄寫的人自己的評語了。
    /// </remarks>
    public required string Quote { get; init; }

    /// <summary>出自哪一則事件，寫事件 id。</summary>
    public required string Event { get; init; }
}

/// <summary>
/// 隊友名冊上的一名，對應 TapTap @臨崖攻略組〈隊友篇〉某張表的一列。
/// </summary>
/// <remarks>
/// 名冊跟事件是兩份資料：事件回答「這一步怎麼走」，名冊回答「這個人能不能招、在哪招、
/// 值不值得帶」。兩邊靠 <see cref="Joins"/> 接起來——那是事件選項 <c>unlocks</c> 裡的字串，
/// 對得上的人才算得出「已招募」。
/// </remarks>
public sealed record CompanionEntry
{
    /// <summary>
    /// 名字，同時當識別碼。重複會在啟動時被擋下來。
    /// </summary>
    /// <remarks>
    /// 用 TapTap 的寫法——它是照遊戲內圖鑑整理的。站上原文另有寫法的（「木晚風」）放進
    /// <see cref="Aliases"/>，既有的事件資料不改。
    /// </remarks>
    public required string Id { get; init; }

    /// <summary>名字上面那行稱號，例如「江南鬼手」「衡山五俠」。</summary>
    public string? Title { get; init; }

    /// <summary>站上原文實際用過的其他叫法，例如朱謙的「鬼手」。搜尋與列表的姓名框都吃這欄。</summary>
    public IReadOnlyList<string> Aliases { get; init; } = [];

    /// <summary>出自第幾張表（1–15）。校稿時照著頁碼開圖對，一頁一個檔剛好 1:1。</summary>
    public required int Page { get; init; }

    /// <summary>那張表的第幾名，從 1 起算。第 1 張開頭那列說明不算。</summary>
    public required int Row { get; init; }

    /// <summary>原表「線」那一欄，名字要出現在 <c>vocabulary.json</c> 裡。跨線的人會列好幾條。</summary>
    public IReadOnlyList<string> Routes { get; init; } = [];

    /// <summary>原表標「圖鑑外」的那兩名：遊戲內圖鑑沒收，但招得到。</summary>
    public bool OutsideCodex { get; init; }

    /// <summary>【年齡】存字串：原表有「？」與「100+」。</summary>
    public string? Age { get; init; }

    /// <summary>【立場】，例如「宋」「中立」。</summary>
    public string? Stance { get; init; }

    /// <summary>【身份】</summary>
    public string? Identity { get; init; }

    /// <summary>【小傳】</summary>
    public string? Bio { get; init; }

    /// <summary>
    /// 入隊時的數值與技藝，照原表的順序與用字，例如 <c>{"等級": 9, "氣血": 750, "暗器": 110}</c>。
    /// </summary>
    /// <remarks>
    /// 只拿來顯示，不參與任何計算。原表不是數字的格不進來，照抄在 <see cref="StatsNote"/>。
    /// </remarks>
    public IReadOnlyDictionary<string, int> Stats { get; init; } = new Dictionary<string, int>();

    /// <summary>數值那一格的附註，例如「武學技法設定未完成」。</summary>
    public string? StatsNote { get; init; }

    /// <summary>【特性】</summary>
    public IReadOnlyList<CompanionTrait> Traits { get; init; } = [];

    /// <summary>沒有特性時原表寫的那句，例如「無戰鬥特性」「特性未實裝」。</summary>
    public string? TraitsNote { get; init; }

    /// <summary>【武功】</summary>
    public IReadOnlyList<CompanionSkill> Wuxue { get; init; } = [];

    /// <summary>武功那一格的附註，例如曲歸帆的「竟然不會衡山劍法」。</summary>
    public string? WuxueNote { get; init; }

    /// <summary>
    /// 【入隊】整段原文照登，不拆結構。
    /// </summary>
    /// <remarks>
    /// 跟武學的【獲取】同一個理由：「（1）…（5）…」「女號-雙主線-…」寫法太多樣，拆了只會拆壞。
    /// 招不到的人這欄寫的是圖鑑怎麼解鎖。
    /// </remarks>
    public required string Join { get; init; }

    /// <summary>【入隊】後面的尾註，例如「江湖線-破廟大俠結局時會退出隊伍」。</summary>
    public string? Note { get; init; }

    /// <summary>原表寫「不可入隊」「無法入隊」的是 false：只進圖鑑，招不到。</summary>
    public bool Recruitable { get; init; } = true;

    /// <summary>原表寫了「會退出」或「離隊」。</summary>
    public bool Leaves { get; init; }

    /// <summary>原表寫了「湊數」或「純廢物」。</summary>
    public bool Filler { get; init; }

    /// <summary>站上攻略明講好用的那一句；沒講過就是 null。只收正面的，負評不收。</summary>
    public CompanionRecommend? Recommend { get; init; }

    /// <summary>
    /// 這個人入隊或歸隊的 unlock，例如 <c>["鬼手入隊", "鬼手歸隊"]</c>。
    /// </summary>
    /// <remarks>
    /// 只放事件選項 <c>unlocks</c> 裡真的有的字串，驗證器會對。對不上的不猜——空著的人
    /// 列表上永遠不會被算成已招募，總比把沒招到的人錯算成已招募好。
    /// </remarks>
    public IReadOnlyList<string> Joins { get; init; } = [];

    /// <summary>
    /// 圖示路徑，例如 <c>img/companions/10-2.jpg</c>。
    /// </summary>
    /// <remarks>
    /// 由 <see cref="Page"/> 與 <see cref="Row"/> 算出來而不存在資料裡：圖示是照原表的格子裁的，
    /// 這樣一個人不可能對到別人的圖。
    /// </remarks>
    public string Portrait => $"img/companions/{Page:00}-{Row}.jpg";
}
