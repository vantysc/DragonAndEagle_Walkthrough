namespace DragonAndEagle.Api.Models;

/// <summary>
/// 配裝項目的種類。決定它在 <c>/loadout</c> 上歸到哪一區。
/// </summary>
/// <remarks>
/// 用列舉而不是自由字串，主要是擋簡繁混用：原文全是簡體，謄寫時打成「装備」「食谱」
/// 這種半簡半繁的字，肉眼幾乎看不出來，但分組會多長出一個只有一項的區塊。
/// </remarks>
public enum LoadoutCategory
{
    /// <summary>外功：劍法、刀法、指法、暗器、棍杖那些。</summary>
    武功,

    /// <summary>內功與根基：道家、佛家、儒家那幾條線。</summary>
    心法,

    /// <summary>穿在身上的：武器、防具、飾品、套裝部件。</summary>
    裝備,

    /// <summary>特性本身——卷軸買的、任務給的、不附在某本武功上的那些。</summary>
    特性,

    /// <summary>做菜用的秘籍。撐屬性的大宗，但學的人有道德門檻。</summary>
    食譜,
}

/// <summary>
/// 一件「該學／該穿／該吃」的東西，以及攻略為什麼推薦它。
/// </summary>
/// <remarks>
/// 這份資料跟 <see cref="GuideEvent"/> 是兩回事，故意分開：事件回答「照順序我現在該做
/// 什麼」，配裝回答「我身上這幾格該放什麼」。同一件裝備會在好幾個階段被提到（拿到、
/// 可以穿了、被更好的換掉），全部塞回事件裡只會讓待辦更長——那正是要解決的問題。
/// </remarks>
public sealed record LoadoutItem
{
    /// <summary>物品原名，同時當識別碼。重複會在啟動時被擋下來。</summary>
    public required string Id { get; init; }

    public required LoadoutCategory Category { get; init; }

    /// <summary>從哪一則事件拿到的。必須是真的存在的事件 id，前端靠它連回原文那一篇。</summary>
    public required string FromEvent { get; init; }

    /// <summary>附帶的特性與效果，例如「七星劍意：劍法傷害 +10、攻擊 +5%」。沒有就留空。</summary>
    public string? Trait { get; init; }

    /// <summary>
    /// 用得上它的條件，沿用 <see cref="Requirement"/> 的寫法，例如 <c>["道德≤5"]</c>。
    /// </summary>
    /// <remarks>
    /// 這欄是「素書是道德 +1，先別吃」那種先後順序的載體：填了之後
    /// <see cref="Rules.RequirementEvaluator"/> 就答得出「還不能學：道德要 ≤5，目前 8」。
    /// </remarks>
    public IReadOnlyList<string> Requires { get; init; } = [];

    /// <summary>限定路線；空的代表不分路線都適用。名字要在 <c>vocabulary.json</c> 裡。</summary>
    public IReadOnlyList<string> Routes { get; init; } = [];

    /// <summary>攻略對它的說明：誰用、什麼時候換掉、值不值得花格子。</summary>
    public required string Advice { get; init; }

    /// <summary>
    /// 是否進 <c>/loadout</c> 的終局推薦表。
    /// </summary>
    /// <remarks>
    /// 過渡期用的東西（大夏劍、桃木劍）也值得記，但混進終局表只會讓人以為要留著。
    /// </remarks>
    public bool Endgame { get; init; }
}
