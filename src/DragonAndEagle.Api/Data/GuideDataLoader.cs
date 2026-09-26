using System.Text.Json;
using System.Text.Json.Serialization;
using DragonAndEagle.Api.Models;
using DragonAndEagle.Api.Rules;

namespace DragonAndEagle.Api.Data;

/// <summary>
/// 從 <c>Data/</c> 讀進攻略資料。
/// </summary>
/// <remarks>
/// 讀完就驗；驗不過直接讓程式起不來。攻略資料錯了而網站照樣跑起來，只會讓玩家照著壞掉的
/// 內容去玩——那比開不起來嚴重得多。
/// </remarks>
public sealed class GuideDataLoader
{
    public const string EventsDirectoryName = "events";
    public const string WuxueDirectoryName = "wuxue";
    public const string CompanionsDirectoryName = "companions";
    public const string MoralityFileName = "morality.json";
    public const string VocabularyFileName = "vocabulary.json";
    public const string LoadoutFileName = "loadout.json";

    /// <summary>
    /// JSON 用 camelCase，跟前端一致；謄寫的人手滑多打一個逗號或想寫註解都放行。
    /// </summary>
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,

        // 資料是人手寫的，"kind": "取得" 才看得懂；寫數字沒人記得 3 是哪一種。
        // 不帶命名原則，列舉的名字就是 JSON 裡要寫的字，兩邊一模一樣。
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>讀取並驗證；<paramref name="imageRoot"/> 給了就一併檢查圖片是否存在。</summary>
    public GuideDataset Load(string dataDirectory, string? imageRoot = null)
    {
        var events = ReadDirectory<GuideEvent>(
            Path.Combine(dataDirectory, EventsDirectoryName), "事件");
        var wuxue = ReadDirectory<WuxueEntry>(
            Path.Combine(dataDirectory, WuxueDirectoryName), "武學");
        var companions = ReadDirectory<CompanionEntry>(
            Path.Combine(dataDirectory, CompanionsDirectoryName), "隊友");
        var checkpoints = ReadArray<MoralityCheckpoint>(Path.Combine(dataDirectory, MoralityFileName));
        var vocabulary = Read<GuideVocabulary>(Path.Combine(dataDirectory, VocabularyFileName));
        var loadout = ReadArray<LoadoutItem>(Path.Combine(dataDirectory, LoadoutFileName));

        return GuideDataValidator.EnsureValid(
            new GuideDataset(events, checkpoints, vocabulary)
            {
                Loadout = loadout,
                Wuxue = wuxue,
                Companions = companions,
            },
            imageRoot);
    }

    /// <summary>
    /// 一個目錄底下所有 <c>.json</c> 串成一份清單：事件是一篇一個檔
    /// （<c>events/00.json</c> … <c>21.json</c>），武學與隊友是一頁一個檔
    /// （<c>wuxue/01.json</c> … <c>27.json</c>、<c>companions/01.json</c> … <c>15.json</c>）。
    /// </summary>
    /// <remarks>
    /// 事件與武學都大到不能擠在單一檔案裡——22 篇事件是兩萬行，375 部武學也差不多。
    /// 找一筆要掃全檔，改壞了也看不出 diff。拆開之後，謄一篇（一頁）就是加一個檔，
    /// 而且校稿時是「開第 N 張圖、開第 N 個檔」的 1:1 對照。隊友只有一百名，拆開是為了
    /// 後面那一半。
    ///
    /// 檔名只決定串接與報錯的順序，事件真正的先後看 <c>order</c>（<see cref="GuideDataset.InOrder"/>
    /// 會重排）。用 <see cref="StringComparer.Ordinal"/> 是因為檔名是補零的兩位數，
    /// 逐字元比就是對的，而且不受執行環境的地區設定影響。
    /// </remarks>
    /// <param name="what">報錯時說的是哪一種資料，例如「事件」。</param>
    private static IReadOnlyList<T> ReadDirectory<T>(string directory, string what)
    {
        if (!Directory.Exists(directory))
        {
            throw new DirectoryNotFoundException($"找不到{what}資料目錄「{directory}」。");
        }

        var files = Directory.EnumerateFiles(directory, "*.json")
            .OrderBy(Path.GetFileName, StringComparer.Ordinal)
            .ToList();

        // 空目錄不會有任何一條驗證規則抓得到——每一條都是「對每一筆」，零筆全都自動通過。
        // 站照樣起得來，只是待辦（圖鑑）永遠是空的，那比開不起來難查得多。
        if (files.Count == 0)
        {
            throw new GuideDataException([$"{what}資料目錄「{directory}」裡一個 .json 都沒有。"]);
        }

        return [.. files.SelectMany(ReadArray<T>)];
    }

    private static IReadOnlyList<T> ReadArray<T>(string path) => Read<List<T>>(path);

    private static T Read<T>(string path) where T : class
    {
        if (!File.Exists(path))
        {
            throw new FileNotFoundException($"找不到攻略資料檔「{path}」。", path);
        }

        using var stream = File.OpenRead(path);

        try
        {
            return JsonSerializer.Deserialize<T>(stream, Options)
                ?? throw new GuideDataException([$"「{path}」的內容是 null。"]);
        }
        catch (JsonException ex)
        {
            // 原始訊息只給位元組位移量，對照著改資料的人得自己數；行號才有用
            throw new GuideDataException(
                [$"「{path}」第 {ex.LineNumber + 1} 行附近的 JSON 有問題：{ex.Message}"]);
        }
    }
}
