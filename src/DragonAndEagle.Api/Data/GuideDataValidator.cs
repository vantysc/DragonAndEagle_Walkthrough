using System.Text.RegularExpressions;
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
public static partial class GuideDataValidator
{
    /// <summary>敘述裡順手寫的事件編號，例如「（a03-36）」。</summary>
    /// <remarks>
    /// 兩位數篇號加兩位數流水號是 22 篇都適用的形狀，中文敘述裡不可能有別的東西長這樣，
    /// 所以不必要求前後有括號——玩家想怎麼寫括號是他的自由。
    /// </remarks>
    [GeneratedRegex(@"a\d{2}-\d{2}")]
    private static partial Regex EventIdMention { get; }

    /// <summary>條件字串裡的比較符號。用來分辨「沒有數值的前提」與「想寫數值但寫壞了」。</summary>
    [GeneratedRegex(@"[<>=≥≤]")]
    private static partial Regex ComparisonOperator { get; }

    /// <summary>
    /// 隊友名冊數值格的欄名：兩行基本數值，加上一行各人不同的技藝。
    /// </summary>
    /// <remarks>
    /// 跟 <see cref="StatNames"/> 那種「不列舉、新增屬性不必改程式」的原則不衝突：那邊是會隨
    /// 遊戲更新而長的存檔數值，這裡是一份已經謄完的 15 張表，欄名就這 25 個。封起來擋的是
    /// 簡繁沒轉乾淨的字——原表是簡體，「剑法」「内力」跟正確的字肉眼幾乎分不出來，
    /// 而畫面會照樣把錯字顯示出來。
    /// </remarks>
    private static readonly HashSet<string> CompanionStatNames =
    [
        "等級", "氣血", "內力", "攻擊", "防禦", "臂力", "定力", "身法", "悟性", "根骨", "道德",
        "劍法", "刀法", "棍杖", "拳掌", "指力", "特殊", "暗器", "音律", "奇門", "醫術", "酒藝", "盜術", "鍛造", "武理",
    ];

    /// <summary>回傳所有問題；沒問題時回空清單。</summary>
    /// <param name="imageRoot">
    /// 圖片根目錄（wwwroot）。給了就順便檢查每張圖真的在硬碟上——圖片路徑是最容易謄錯的一欄。
    /// </param>
    public static IReadOnlyList<string> Validate(GuideDataset dataset, string? imageRoot = null)
    {
        List<string> problems = [];

        ValidateEvents(dataset.Events, imageRoot, problems);
        ValidateVocabulary(dataset.Events, dataset.Vocabulary, problems);
        ValidateReferences(dataset.Events, problems);
        ValidateRouteOrder(dataset.Events, problems);
        ValidateCheckpoints(dataset.MoralityCheckpoints, dataset.Events, problems);
        ValidateLoadout(dataset.Loadout, dataset.Events, dataset.Vocabulary, problems);
        ValidateWuxue(dataset.Wuxue, problems);
        ValidateCompanions(dataset.Companions, dataset.Events, dataset.Vocabulary, imageRoot, problems);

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

            // 漏標的話那件事會靜靜地從待辦上消失，玩家不會知道自己少看到什麼，所以擋在這裡
            if (e.Kind is null)
            {
                problems.Add(
                    $"事件「{e.Id}」（{e.Title}）沒有標 kind，"
                    + $"要從 {string.Join("、", Enum.GetNames<EventKind>())} 裡挑一個");
            }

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

    /// <summary>路線名與出身名只能用 <c>vocabulary.json</c> 列過的，擋錯字。</summary>
    private static void ValidateVocabulary(
        IReadOnlyList<GuideEvent> events, GuideVocabulary vocabulary, List<string> problems)
    {
        const string file = GuideDataLoader.VocabularyFileName;

        foreach (var e in events)
        {
            foreach (var route in e.Routes.Where(r => !vocabulary.Routes.Contains(r)))
            {
                problems.Add($"事件「{e.Id}」標成路線「{route}」專屬，但 {file} 沒有這條路線");
            }

            if (e.OriginExclusive is { } origin && !vocabulary.Origins.Contains(origin))
            {
                problems.Add($"事件「{e.Id}」限定出身「{origin}」，但 {file} 沒有這個出身");
            }

            foreach (var c in e.Choices)
            {
                if (c.Route is { } picked && !vocabulary.Routes.Contains(picked))
                {
                    problems.Add($"事件「{e.Id}」的選項「{c.Text}」走上路線「{picked}」，但 {file} 沒有這條路線");
                }
            }
        }
    }

    /// <summary>選項說會鎖掉的東西、敘述裡提到的事件編號，另一頭真的存在嗎。</summary>
    private static void ValidateReferences(IReadOnlyList<GuideEvent> events, List<string> problems)
    {
        var ids = events.Select(e => e.Id).ToHashSet();

        var obtainable = Obtainable(events);

        foreach (var e in events)
        {
            foreach (var c in e.Choices)
            {
                foreach (var locked in c.LocksEvents.Where(id => !ids.Contains(id)))
                {
                    problems.Add($"事件「{e.Id}」的選項「{c.Text}」說會鎖掉事件「{locked}」，但沒有這個事件");
                }

                foreach (var lost in c.Locks.Where(l => !obtainable.Contains(l)))
                {
                    problems.Add($"事件「{e.Id}」的選項「{c.Text}」鎖掉「{lost}」，但沒有任何選項給得到它——多半是兩邊其中一邊打錯字");
                }
            }

            // 前置與伏筆常常隔了好幾篇（「先在藥王洞摘的那顆大蟠桃」），寫成 id 才不必叫玩家
            // 自己回想。但 note 是純敘述、沒有任何程式會去解讀它，指錯了也就靜靜指向空氣。
            foreach (var mentioned in Prose(e).SelectMany(t => EventIdMention.Matches(t))
                         .Select(m => m.Value)
                         .Distinct()
                         .Where(id => !ids.Contains(id)))
            {
                problems.Add($"事件「{e.Id}」的敘述裡提到事件「{mentioned}」，但沒有這個事件");
            }
        }
    }

    /// <summary>
    /// 全站給得到的東西（隊友、武功、道具、特性）。
    /// </summary>
    /// <remarks>
    /// 取得物是開放集合，沒有清單可對，只能拿「有沒有人給得到」當唯一線索。兩邊都是
    /// 手打的中文字，錯字必然只出現在其中一邊，所以這個對照抓得到。
    /// <c>locks</c> 與道德檢查點的變體都對這一份。
    /// </remarks>
    private static HashSet<string> Obtainable(IReadOnlyList<GuideEvent> events) =>
        events.SelectMany(e => e.Choices).SelectMany(c => c.Unlocks).ToHashSet();

    /// <summary>一個事件裡所有人寫給人看的欄位。</summary>
    private static IEnumerable<string> Prose(GuideEvent e)
    {
        if (e.Note is { } note) yield return note;
        if (e.Warning is { } warning) yield return warning;

        foreach (var choice in e.Choices)
        {
            if (choice.Note is { } choiceNote) yield return choiceNote;
        }
    }

    /// <summary>路線專屬的事件不能排在決定那條路線的分歧之前。</summary>
    /// <remarks>
    /// <c>RouteFilter</c> 只看事件的 <c>Routes</c>：專屬事件排在分歧前面，代表玩家還沒選路線，
    /// 那筆就已經依「目前勾了哪條路線」被列進待辦或被濾掉了，兩種都是錯的。
    ///
    /// 找不到對應分歧時放行——謄寫是一篇一篇來的，路線專屬的事件可能先進資料，決定它的
    /// 那個分歧還在後面幾篇。名字有沒有打錯由 <see cref="ValidateVocabulary"/> 管。
    /// </remarks>
    private static void ValidateRouteOrder(IReadOnlyList<GuideEvent> events, List<string> problems)
    {
        var decidedAt = events
            .SelectMany(e => e.Choices.Select(c => (c.Route, e.Order)))
            .Where(x => x.Route is not null)
            .GroupBy(x => x.Route!)
            .ToDictionary(g => g.Key, g => g.Min(x => x.Order));

        foreach (var e in events)
        {
            foreach (var route in e.Routes)
            {
                if (decidedAt.TryGetValue(route, out var fork) && e.Order <= fork)
                {
                    problems.Add(
                        $"事件「{e.Id}」（順序 {e.Order}）標成「{route}」專屬，"
                        + $"卻排在選出這條路線的分歧（順序 {fork}）之前");
                }
            }
        }
    }

    private static void ValidateCheckpoints(
        IReadOnlyList<MoralityCheckpoint> checkpoints,
        IReadOnlyList<GuideEvent> events,
        List<string> problems)
    {
        foreach (var duplicate in Duplicates(checkpoints.Select(c => c.Id)))
        {
            problems.Add($"道德檢查點 id「{duplicate}」重複了");
        }

        var obtainable = Obtainable(events);

        foreach (var c in checkpoints)
        {
            CheckTarget(c.Id, c.Target);

            foreach (var v in c.Variants)
            {
                CheckTarget(c.Id, v.Target);

                // 跟 locks 同一個道理：兩邊都是手打的中文字，錯字必然只出現在其中一邊。
                // 對不上的話這個變體永遠不會命中，而畫面上什麼都不會說。
                if (!obtainable.Contains(v.WhenUnlocked))
                {
                    problems.Add(
                        $"道德檢查點「{c.Id}」的變體掛在「{v.WhenUnlocked}」上，"
                        + "但沒有任何選項給得到它——多半是兩邊其中一邊打錯字");
                }
            }

            foreach (var duplicate in Duplicates(c.Variants.Select(v => v.WhenUnlocked)))
            {
                problems.Add($"道德檢查點「{c.Id}」有兩個變體都掛在「{duplicate}」上，第二個永遠輪不到");
            }
        }

        void CheckTarget(string id, string text)
        {
            if (!Requirement.TryParse(text, out var target))
            {
                problems.Add($"道德檢查點「{id}」的目標「{text}」看不懂，格式應為「道德≥數值」");
                return;
            }

            // MoralityTimeline 只會拿玩家的道德去比，寫成別的屬性等於這個檢查點永遠不會成立
            if (target.Stat != StatNames.Morality)
            {
                problems.Add($"道德檢查點「{id}」的目標寫成「{text}」，但道德時間軸只能針對「{StatNames.Morality}」");
            }
        }
    }

    /// <summary>
    /// 配裝資料的四道檢查，全部沿用前面已經在用的那幾種寫法。
    /// </summary>
    /// <remarks>
    /// <c>fromEvent</c> 那一條最重要：配裝表上每一項都要連得回「在哪裡拿到」，斷了的話
    /// 玩家看到一件推薦裝備卻不知道去哪找，比不列還糟。
    /// </remarks>
    private static void ValidateLoadout(
        IReadOnlyList<LoadoutItem> loadout,
        IReadOnlyList<GuideEvent> events,
        GuideVocabulary vocabulary,
        List<string> problems)
    {
        foreach (var duplicate in Duplicates(loadout.Select(i => i.Id)))
        {
            problems.Add($"配裝項目「{duplicate}」重複了");
        }

        var ids = events.Select(e => e.Id).ToHashSet();

        foreach (var item in loadout)
        {
            if (!ids.Contains(item.FromEvent))
            {
                problems.Add($"配裝項目「{item.Id}」說是從事件「{item.FromEvent}」拿到的，但沒有這個事件");
            }

            foreach (var requirement in item.Requires)
            {
                if (!Requirement.TryParse(requirement, out _))
                {
                    problems.Add(
                        $"配裝項目「{item.Id}」的條件「{requirement}」看不懂，"
                        + "格式應為「屬性≥數值」，例如「道德≤5」");
                }
            }

            foreach (var route in item.Routes.Where(r => !vocabulary.Routes.Contains(r)))
            {
                problems.Add(
                    $"配裝項目「{item.Id}」標成路線「{route}」專屬，"
                    + $"但 {GuideDataLoader.VocabularyFileName} 沒有這條路線");
            }
        }
    }

    /// <summary>
    /// 武學圖鑑的檢查。
    /// </summary>
    /// <remarks>
    /// 跟 <see cref="ValidateLoadout"/> 最大的不同在 <c>requires</c>：這裡的【條件】混了
    /// 「劍法≥160」與「特性·佛家根基」兩種東西，後者沒有數值、解析不了，但它是合法內容
    /// ——原表就是這樣寫的。所以不能一律要求解析得過，只在字串裡真的有比較符號、卻又
    /// 解析不出來時才報錯，那才是打錯字。
    /// <para>
    /// 星級與威力也不能照「未實裝就一定沒有數據」去擋：羅雀步、無妄咒這幾部原表給了
    /// 完整的星級與加成，只是【獲取】寫「主角無法獲取」。真正成立的規則反過來寫——
    /// 已實裝的一定要有星級與威力。
    /// </para>
    /// </remarks>
    private static void ValidateWuxue(IReadOnlyList<WuxueEntry> wuxue, List<string> problems)
    {
        foreach (var duplicate in Duplicates(wuxue.Select(w => w.Id)))
        {
            problems.Add($"武學「{duplicate}」重複了");
        }

        foreach (var w in wuxue)
        {
            if (w.Stars is { } stars and (< 1 or > 10))
            {
                problems.Add($"武學「{w.Id}」的星級是 {stars}，原表只到 1–10");
            }

            if (w.Implemented && w.Stars is null)
            {
                problems.Add($"武學「{w.Id}」標成已實裝，卻沒有星級");
            }

            // 心法那種本來就是 0，那是原表寫的實值；留空是漏謄
            if (w.Implemented && w.Power is null)
            {
                problems.Add($"武學「{w.Id}」標成已實裝，卻沒有威力");
            }

            if (string.IsNullOrWhiteSpace(w.Source))
            {
                problems.Add($"武學「{w.Id}」沒有寫獲取方法");
            }

            // 頁碼是校稿時「開第 N 張圖對第 N 個檔」的依據，指到不存在的頁就對不起來
            if (w.Page is < 1 or > 27)
            {
                problems.Add($"武學「{w.Id}」的頁碼 {w.Page} 不在 1–27");
            }

            foreach (var requirement in w.Requires)
            {
                if (Requirement.TryParse(requirement, out _)) continue;

                // 「特性·佛家根基」「限女子修煉」沒有數值，照原文留著，只是不參與計算
                if (!ComparisonOperator.IsMatch(requirement)) continue;

                problems.Add(
                    $"武學「{w.Id}」的條件「{requirement}」有比較符號卻解析不出來，"
                    + "格式應為「屬性≥數值」，例如「劍法≥160」");
            }
        }
    }

    /// <summary>
    /// 隊友名冊的檢查。
    /// </summary>
    /// <remarks>
    /// 最要緊的是 <c>joins</c> 那兩道：一道跟 <c>locks</c> 一樣對「有沒有選項給得到」，另一道
    /// 要求那串字裡寫著這個人的名字、稱號或別名。後者擋的是把別人的入隊掛到這個人身上——
    /// 那種錯每一筆都還是合法資料，不會有別的規則紅，只會讓列表把沒招到的人標成已招募。
    /// <para>
    /// 推薦引文要是那則事件裡逐字的一段：改寫過的話，「攻略推薦」就變成謄寫的人自己的評語。
    /// </para>
    /// </remarks>
    private static void ValidateCompanions(
        IReadOnlyList<CompanionEntry> companions,
        IReadOnlyList<GuideEvent> events,
        GuideVocabulary vocabulary,
        string? imageRoot,
        List<string> problems)
    {
        foreach (var duplicate in Duplicates(companions.Select(c => c.Id)))
        {
            problems.Add($"隊友「{duplicate}」重複了");
        }

        // 圖示是照（頁, 列）那一格裁的，兩個人擠在同一格就有一個人拿到別人的臉
        foreach (var duplicate in Duplicates(companions.Select(c => (c.Page, c.Row))))
        {
            var ids = string.Join("、", companions.Where(c => (c.Page, c.Row) == duplicate).Select(c => c.Id));
            problems.Add($"第 {duplicate.Page} 張表第 {duplicate.Row} 列被 {ids} 共用，圖示會對錯人");
        }

        var obtainable = Obtainable(events);

        foreach (var c in companions)
        {
            if (c.Page is < 1 or > 15)
            {
                problems.Add($"隊友「{c.Id}」的頁碼 {c.Page} 不在 1–15");
            }

            if (c.Row < 1)
            {
                problems.Add($"隊友「{c.Id}」的列號是 {c.Row}，要從 1 起算");
            }

            if (string.IsNullOrWhiteSpace(c.Join))
            {
                problems.Add($"隊友「{c.Id}」沒有寫入隊方法");
            }

            if (c.Routes.Count == 0)
            {
                problems.Add($"隊友「{c.Id}」沒有標路線，原表每一列都有「線」那一欄");
            }

            foreach (var route in c.Routes.Where(r => !vocabulary.Routes.Contains(r)))
            {
                problems.Add(
                    $"隊友「{c.Id}」標在路線「{route}」，"
                    + $"但 {GuideDataLoader.VocabularyFileName} 沒有這條路線");
            }

            foreach (var stat in c.Stats.Keys.Where(k => !CompanionStatNames.Contains(k)))
            {
                problems.Add($"隊友「{c.Id}」的數值欄「{stat}」不是原表的欄名，多半是簡繁沒轉乾淨");
            }

            foreach (var skill in c.Wuxue)
            {
                if (skill.Stars is { } stars and (< 1 or > 10))
                {
                    problems.Add($"隊友「{c.Id}」的武功「{skill.Name}」星級是 {stars}，原表只到 1–10");
                }
            }

            // 原表每個有數值的人都有【特性】那一格，沒有特性也會寫「無戰鬥特性」，兩樣都空就是漏謄。
            // 招不到的那幾位整格都是空的，所以只問有數值的。
            if (c.Stats.Count > 0 && c.Traits.Count == 0 && c.TraitsNote is null)
            {
                problems.Add($"隊友「{c.Id}」有數值卻沒有特性，原表沒有特性時也會寫「無戰鬥特性」");
            }

            if (c.Recommend is { } recommend)
            {
                var source = events.FirstOrDefault(e => e.Id == recommend.Event);

                if (source is null)
                {
                    problems.Add($"隊友「{c.Id}」的攻略推薦說出自事件「{recommend.Event}」，但沒有這個事件");
                }
                else if (!Quotable(source).Any(text => text.Contains(recommend.Quote, StringComparison.Ordinal)))
                {
                    problems.Add(
                        $"隊友「{c.Id}」的攻略推薦引文不在事件「{recommend.Event}」的標題或敘述裡"
                        + "——引文要逐字照抄");
                }
            }

            foreach (var join in c.Joins)
            {
                if (!obtainable.Contains(join))
                {
                    problems.Add(
                        $"隊友「{c.Id}」的入隊掛在「{join}」上，但沒有任何選項給得到它"
                        + "——多半是兩邊其中一邊打錯字");
                }

                if (!NamesOf(c).Any(name => join.Contains(name, StringComparison.Ordinal)))
                {
                    problems.Add(
                        $"隊友「{c.Id}」的入隊掛在「{join}」上，但那串字裡沒有這個人的名字、稱號或別名"
                        + "——八成是掛到別人身上了");
                }
            }

            if (imageRoot is null) continue;

            var portrait = Path.Combine(imageRoot, c.Portrait.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(portrait)) problems.Add($"隊友「{c.Id}」的圖示「{c.Portrait}」不存在");
        }
    }

    /// <summary>攻略推薦的引文可以出自哪幾段字：<see cref="Prose"/> 再加上標題。</summary>
    /// <remarks>兩位劍神那句「頂級打手 ×2」就寫在標題上。</remarks>
    private static IEnumerable<string> Quotable(GuideEvent e) => Prose(e).Prepend(e.Title);

    /// <summary>一個隊友在 unlock 字串裡可能被寫成的樣子。</summary>
    private static IEnumerable<string> NamesOf(CompanionEntry c)
    {
        yield return c.Id;
        if (c.Title is { } title) yield return title;

        foreach (var alias in c.Aliases)
        {
            yield return alias;
        }
    }

    private static IEnumerable<T> Duplicates<T>(IEnumerable<T> values)
        => values.GroupBy(v => v).Where(g => g.Count() > 1).Select(g => g.Key);
}
