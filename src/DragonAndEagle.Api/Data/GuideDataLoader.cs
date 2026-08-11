using System.Text.Json;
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

    /// <summary>
    /// JSON 用 camelCase，跟前端一致；謄寫的人手滑多打一個逗號或想寫註解都放行。
    /// </summary>
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    /// <summary>讀取並驗證；<paramref name="imageRoot"/> 給了就一併檢查圖片是否存在。</summary>
    public GuideDataset Load(string dataDirectory, string? imageRoot = null)
    {
        var events = ReadArray<GuideEvent>(Path.Combine(dataDirectory, EventsFileName));
        var checkpoints = ReadArray<MoralityCheckpoint>(Path.Combine(dataDirectory, MoralityFileName));

        return GuideDataValidator.EnsureValid(new GuideDataset(events, checkpoints), imageRoot);
    }

    private static IReadOnlyList<T> ReadArray<T>(string path)
    {
        if (!File.Exists(path))
        {
            throw new FileNotFoundException($"找不到攻略資料檔「{path}」。", path);
        }

        using var stream = File.OpenRead(path);

        try
        {
            return JsonSerializer.Deserialize<List<T>>(stream, Options)
                ?? throw new GuideDataException([$"「{path}」的內容是 null，應該是一個陣列。"]);
        }
        catch (JsonException ex)
        {
            // 原始訊息只給位元組位移量，對照著改資料的人得自己數；行號才有用
            throw new GuideDataException(
                [$"「{path}」第 {ex.LineNumber + 1} 行附近的 JSON 有問題：{ex.Message}"]);
        }
    }
}
