using System.Text.RegularExpressions;

namespace DragonAndEagle.Api.Data;

/// <summary>原文列表用的摘要，不含正文。</summary>
public sealed record ArticleSummary(
    int Number,
    string Title,
    string? SourceUrl,
    string? BilibiliUrl,
    int ImageCount);

/// <summary>一篇繁體原文。</summary>
public sealed record Article(
    int Number,
    string Title,
    string? SourceUrl,
    string? BilibiliUrl,
    int ImageCount,
    string Body)
{
    public ArticleSummary ToSummary() => new(Number, Title, SourceUrl, BilibiliUrl, ImageCount);
}

/// <summary>
/// 22 篇繁體原文。
/// </summary>
/// <remarks>
/// 結構化的攻略事件是人挑過、重寫過的，難免有取捨；原文全文頁是那份取捨的對照組——
/// 想確認「攻略到底怎麼寫的」時可以直接翻回去看。正文原樣送出不在後端轉 HTML，
/// 交給前端渲染，這樣 API 回的東西跟 <c>sources/tc/</c> 裡的檔案是同一個東西。
/// </remarks>
public sealed partial class ArticleLibrary
{
    // 檔案是 node 寫出來的（LF），但 git 設定會在簽出時換成 CRLF，兩種都要吃
    [GeneratedRegex(@"^---\r?\n(?<meta>.*?)\r?\n---\r?\n\r?\n(?<body>.*)$", RegexOptions.Singleline)]
    private static partial Regex Frontmatter { get; }

    [GeneratedRegex(@"^(?<number>\d+)\.md$", RegexOptions.IgnoreCase)]
    private static partial Regex FileName { get; }

    private readonly Dictionary<int, Article> _articles;

    private ArticleLibrary(Dictionary<int, Article> articles) => _articles = articles;

    public IReadOnlyList<ArticleSummary> Summaries =>
        field ??= [.. _articles.Values.OrderBy(a => a.Number).Select(a => a.ToSummary())];

    public Article? Find(int number) => _articles.GetValueOrDefault(number);

    /// <summary>讀入目錄下所有 <c>NN.md</c>。</summary>
    public static ArticleLibrary LoadFrom(string directory)
    {
        if (!Directory.Exists(directory))
        {
            throw new DirectoryNotFoundException($"找不到原文目錄「{directory}」，請先跑 npm run pipeline。");
        }

        Dictionary<int, Article> articles = [];

        foreach (var path in Directory.EnumerateFiles(directory, "*.md"))
        {
            var match = FileName.Match(Path.GetFileName(path));
            if (!match.Success) continue;

            var number = int.Parse(match.Groups["number"].Value);
            articles[number] = Parse(number, File.ReadAllText(path));
        }

        return new ArticleLibrary(articles);
    }

    internal static Article Parse(int number, string text)
    {
        var match = Frontmatter.Match(text);

        // 沒有 frontmatter 也照樣讀得出來，只是標題只好退回用篇號
        if (!match.Success) return new Article(number, $"第 {number} 篇", null, null, 0, text);

        var meta = ReadMeta(match.Groups["meta"].Value);

        return new Article(
            Number: number,
            Title: meta.GetValueOrDefault("title") is { Length: > 0 } title ? title : $"第 {number} 篇",
            SourceUrl: meta.GetValueOrDefault("sourceUrl"),
            BilibiliUrl: meta.GetValueOrDefault("bilibiliUrl"),
            ImageCount: int.TryParse(meta.GetValueOrDefault("images"), out var images) ? images : 0,
            Body: match.Groups["body"].Value);
    }

    private static Dictionary<string, string> ReadMeta(string block)
    {
        Dictionary<string, string> meta = [];

        foreach (var line in block.Split('\n'))
        {
            // 值本身可能含冒號（網址就是），所以只切第一個「: 」
            var separator = line.IndexOf(": ", StringComparison.Ordinal);
            if (separator == -1) continue;

            meta[line[..separator].Trim()] = line[(separator + 2)..].Trim();
        }

        return meta;
    }
}
