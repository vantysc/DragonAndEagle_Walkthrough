using System.Text.RegularExpressions;
using DragonAndEagle.Api.Data;
using DragonAndEagle.Api.Models;

namespace DragonAndEagle.Api.Rules;

/// <summary>原文裡的一段命中，附上它落在哪一篇的哪個地點。</summary>
public sealed record ArticleHit(int Article, string ArticleTitle, string? Location, string Text);

/// <summary>
/// 四種語料各一袋：原文、配裝、武學、隊友。
/// </summary>
/// <remarks>
/// 分袋的標準是「點下去會到哪一頁」。原本還有一袋「事件」，拿掉了：事件卡上沒有自己的
/// 深連結，點下去也只是跳到它出自的那一篇原文，所以那一袋跟原文那一袋指到同一個地方，
/// 只是把同一件事列兩次。配裝、武學與隊友不一樣——它們分別連到 <c>/loadout</c>、
/// <c>/wuxue</c> 與 <c>/companions</c>，是另外三個頁面、另外三份整理。
/// <para>
/// 武學也不能併進配裝那一袋：同一個名字在兩邊的意思不同，配裝那筆說的是「該不該帶」，
/// 圖鑑那筆說的是「幾星、什麼條件、去哪學」，而且圖鑑有另外一百多部配裝根本沒收。
/// </para>
/// </remarks>
public sealed record SearchResults(
    IReadOnlyList<ArticleHit> Articles,
    IReadOnlyList<LoadoutItem> Loadout,
    IReadOnlyList<WuxueEntry> Wuxue,
    IReadOnlyList<CompanionEntry> Companions);

/// <summary>
/// 全站搜尋：22 篇原文，加上整份配裝表、武學圖鑑與隊友名冊。
/// </summary>
/// <remarks>
/// 就是一次子字串掃描——不建索引、不分詞、不算相關度。語料只有 284 KB，而且啟動時
/// 就整包在記憶體裡（<see cref="ArticleLibrary"/> 與 <see cref="GuideDataset"/> 都是
/// singleton），最壞的查詢字「道德」全站兩百多段命中，掃一次的成本遠低於維護索引。
/// <para>
/// 中文沒有詞邊界，分詞只會把「妙手空空」切壞，所以刻意不做。比對用
/// <see cref="StringComparison.OrdinalIgnoreCase"/>：英數的大小寫吃得到，又不會像
/// culture-aware 比對那樣在 CJK 上出現「等價但不相等」的怪事。排序照篇號與原文順序，
/// 那正好是遊戲的時間順序——比任何相關度分數都好用。
/// </para>
/// </remarks>
public sealed partial class GuideSearch(GuideDataset dataset, ArticleLibrary articles)
{
    // 原文是「一段一件事、空行隔開」，所以命中單位就是段落，不必自己開字元視窗。
    // 檔案原本是 LF，git 簽出時會換成 CRLF，兩種都要吃（理由同 ArticleLibrary）。
    [GeneratedRegex(@"\r?\n\s*\r?\n")]
    private static partial Regex ParagraphBreak { get; }

    /// <summary>地點標記，例如「~襄陽城」單獨一行。跟前端 <c>lib/markdown.ts</c> 是同一個約定。</summary>
    [GeneratedRegex(@"^~(.+)$", RegexOptions.Multiline)]
    private static partial Regex Location { get; }

    /// <summary>純圖片的段落，例如 <c>![Image 16](img/04/016.jpg)</c>。</summary>
    [GeneratedRegex(@"^(!\[[^\]]*\]\([^)]*\)\s*)+$")]
    private static partial Regex ImageOnly { get; }

    private IReadOnlyList<ArticleHit> Paragraphs => field ??= [.. Split()];

    public SearchResults Search(string? query)
    {
        // 空字串會命中所有東西，回整包語料沒有意義。回空結果而不是 400，前端的空狀態
        // 就不必再處理一種錯誤。
        var q = query?.Trim();
        if (string.IsNullOrEmpty(q)) return new SearchResults([], [], [], []);

        return new SearchResults(
            Articles: [.. Paragraphs.Where(p => Contains(p.Text, q) || Contains(p.Location, q))],
            Loadout: [.. dataset.Loadout.Where(i => Matches(i, q))],
            Wuxue: [.. dataset.Wuxue.Where(w => Matches(w, q))],
            Companions: [.. dataset.Companions.Where(c => Matches(c, q))]);
    }

    private static bool Contains(string? haystack, string needle) =>
        haystack is not null && haystack.Contains(needle, StringComparison.OrdinalIgnoreCase);

    private static bool Matches(LoadoutItem item, string q) =>
        Contains(item.Id, q) || Contains(item.Trait, q) || Contains(item.Advice, q);

    // 【範圍】沒進來：「3格內單體攻擊」這種寫法幾百部都一樣，搜「3格」會回半份圖鑑。
    private static bool Matches(WuxueEntry entry, string q) =>
        Contains(entry.Id, q) || Contains(entry.Trait, q) || Contains(entry.Effect, q)
        || Contains(entry.Bonus, q) || Contains(entry.Source, q);

    // 別名一定要進來：原文叫的是「鬼手」，圖鑑寫的是「朱謙」。數值、年齡與立場沒進來——
    // 搜「宋」或任何一個數字都會回半份名冊。
    private static bool Matches(CompanionEntry c, string q) =>
        Contains(c.Id, q) || Contains(c.Title, q) || c.Aliases.Any(a => Contains(a, q))
        || Contains(c.Identity, q) || Contains(c.Bio, q)
        || c.Traits.Any(t => Contains(t.Name, q) || Contains(t.Effect, q))
        || c.Wuxue.Any(w => Contains(w.Name, q))
        || Contains(c.Join, q) || Contains(c.Note, q);

    private IEnumerable<ArticleHit> Split()
    {
        foreach (var summary in articles.Summaries)
        {
            var article = articles.Find(summary.Number)!;
            string? location = null;

            foreach (var raw in ParagraphBreak.Split(article.Body))
            {
                var text = raw.Trim();
                if (text.Length == 0) continue;

                // 地點標記本身不是內容，但要記著當後面幾段的麵包屑
                if (Location.Match(text) is { Success: true } marker)
                {
                    location = marker.Groups[1].Value.Trim();
                    continue;
                }

                // 純圖片段落跳過，否則搜「img」或任何數字會整頁都是噪音
                if (ImageOnly.IsMatch(text)) continue;

                yield return new ArticleHit(article.Number, article.Title, location, text);
            }
        }
    }
}
