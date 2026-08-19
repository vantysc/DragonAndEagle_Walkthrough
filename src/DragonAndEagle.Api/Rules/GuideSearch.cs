using System.Text.RegularExpressions;
using DragonAndEagle.Api.Data;
using DragonAndEagle.Api.Models;

namespace DragonAndEagle.Api.Rules;

/// <summary>原文裡的一段命中，附上它落在哪一篇的哪個地點。</summary>
public sealed record ArticleHit(int Article, string ArticleTitle, string? Location, string Text);

/// <summary>三種語料各一袋。前端把事件與配裝排在原文上面。</summary>
public sealed record SearchResults(
    IReadOnlyList<ArticleHit> Articles,
    IReadOnlyList<GuideEvent> Events,
    IReadOnlyList<LoadoutItem> Loadout);

/// <summary>
/// 全站搜尋：22 篇原文、全部事件、全部配裝。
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
        if (string.IsNullOrEmpty(q)) return new SearchResults([], [], []);

        return new SearchResults(
            Articles: [.. Paragraphs.Where(p => Contains(p.Text, q) || Contains(p.Location, q))],
            Events: [.. dataset.InOrder.Where(e => Matches(e, q))],
            Loadout: [.. dataset.Loadout.Where(i => Matches(i, q))]);
    }

    private static bool Contains(string? haystack, string needle) =>
        haystack is not null && haystack.Contains(needle, StringComparison.OrdinalIgnoreCase);

    private static bool Matches(GuideEvent e, string q) =>
        Contains(e.Title, q)
        || Contains(e.Note, q)
        || Contains(e.Warning, q)
        || Contains(e.Region, q)
        || Contains(e.Location, q)
        || e.Choices.Any(c =>
            Contains(c.Text, q)
            || Contains(c.Note, q)
            || c.Unlocks.Any(u => Contains(u, q))
            || c.Locks.Any(l => Contains(l, q)));

    private static bool Matches(LoadoutItem item, string q) =>
        Contains(item.Id, q) || Contains(item.Trait, q) || Contains(item.Advice, q);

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
