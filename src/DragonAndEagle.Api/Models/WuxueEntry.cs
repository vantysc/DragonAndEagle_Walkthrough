namespace DragonAndEagle.Api.Models;

/// <summary>
/// 武學的小類，對應原表「小類」欄的十種寫法。
/// </summary>
/// <remarks>
/// 跟 <see cref="LoadoutCategory"/> 同一個理由用列舉而不是自由字串：原表是簡體，謄寫時
/// 打成「剑法」「拳撐」這種半簡半繁的字肉眼幾乎看不出來，但篩選列會多長出一個只有
/// 一項的分類。成員順序就是列表頁分類按鈕的順序，也是原表封面總表的順序。
/// </remarks>
public enum WuxueCategory
{
    劍法,
    刀法,
    棍法,
    拳掌,
    指法,

    /// <summary>爪、腿、獅吼那些不成一類的招式。小類欄寫「特殊」，封面總表寫「特武」。</summary>
    特殊,

    音律,
    暗器,

    /// <summary>內功、心法、陣法、食譜——不直接打人的那些，威力多半是 0。</summary>
    功法,

    /// <summary>一週目最多學得到幾部的壓箱底，星級全在 8 以上。</summary>
    絕學,
}

/// <summary>
/// 武學圖鑑裡的一部武學，對應原表的一列。
/// </summary>
/// <remarks>
/// 這份資料跟 <see cref="LoadoutItem"/> 是兩回事，故意分開：配裝表是一份 312 件的終局
/// 策展清單，回答「這週目最後該帶什麼」，故意不完整；圖鑑是全部 375 部，回答的是
/// 「衡山劍法幾星？」「太玄劍法要練到多少劍法才學得起來？」。兩邊靠 <see cref="Id"/>
/// 對得起來，重疊的那一百多部會在圖鑑上標成「攻略推薦」。
/// </remarks>
public sealed record WuxueEntry
{
    /// <summary>武學原名，同時當識別碼。重複會在啟動時被擋下來。</summary>
    public required string Id { get; init; }

    public required WuxueCategory Category { get; init; }

    /// <summary>出自原表第幾頁（1–27）。校稿時照著頁碼開圖對，一頁一個檔剛好 1:1。</summary>
    public required int Page { get; init; }

    /// <summary>星級 1–10。不是五顆星滿分——絕學頂到 10，劍法最高 8。</summary>
    public int? Stars { get; init; }

    /// <summary>
    /// 威力倍率。
    /// </summary>
    /// <remarks>
    /// 功法與絕學絕大多數是 <c>0</c>，那是原表寫的實值，跟「不知道」（<c>null</c>）不是
    /// 同一件事——所以沒有折成 0。真正的 <c>null</c> 只出現在未實裝那幾部。
    /// </remarks>
    public int? Power { get; init; }

    /// <summary>
    /// 【條件】，沿用 <see cref="Requirement"/> 的寫法，例如 <c>["劍法≥160", "悟性&lt;5"]</c>。
    /// </summary>
    /// <remarks>
    /// 這一欄混了兩種東西：「劍法≥160」這種現成的數值門檻，以及「特性·佛家根基」
    /// 「限女子修煉」這種沒有數值的前提。兩種都照原文留著，只有前者算得出「目前可學」。
    /// </remarks>
    public IReadOnlyList<string> Requires { get; init; } = [];

    /// <summary>【加成】每升一級加什麼、共幾級。</summary>
    public string? Bonus { get; init; }

    /// <summary>【範圍】打得到哪幾格。</summary>
    public string? Range { get; init; }

    /// <summary>【特性】附帶的特性名，例如「七星劍意」。沒有就留空。</summary>
    public string? Trait { get; init; }

    /// <summary>【效果】</summary>
    public string? Effect { get; init; }

    /// <summary>
    /// 【獲取】整段原文照登，不拆結構。
    /// </summary>
    /// <remarks>
    /// 那一欄的寫法太多樣（「（1）…（2）…」「羽衣線-宿命之戰：…」「4級未鑒定古董鑒定出」），
    /// 拆了只會拆壞。未實裝的那幾部寫「主角無法獲取」。
    /// </remarks>
    public required string Source { get; init; }

    /// <summary>遊戲裡拿不拿得到。375 部裡有 26 部是 false。</summary>
    /// <remarks>
    /// false 不代表沒有數據——羅雀步、無妄咒這幾部原表給了完整的星級與加成，只是
    /// 【獲取】寫「主角無法獲取」。真正整列都是「?」的才會連星級都留空。
    /// </remarks>
    public bool Implemented { get; init; } = true;
}
