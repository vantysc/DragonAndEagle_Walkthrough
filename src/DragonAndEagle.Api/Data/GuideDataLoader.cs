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
    public const string EventsFileName = "events.json";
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
        var events = ReadArray<GuideEvent>(Path.Combine(dataDirectory, EventsFileName));
        var checkpoints = ReadArray<MoralityCheckpoint>(Path.Combine(dataDirectory, MoralityFileName));
        var vocabulary = Read<GuideVocabulary>(Path.Combine(dataDirectory, VocabularyFileName));
        var loadout = ReadArray<LoadoutItem>(Path.Combine(dataDirectory, LoadoutFileName));

        return GuideDataValidator.EnsureValid(
            new GuideDataset(events, checkpoints, vocabulary) { Loadout = loadout }, imageRoot);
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
