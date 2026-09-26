using DragonAndEagle.Api.Data;

namespace DragonAndEagle.Api.Tests.Data;

/// <summary>
/// 事件資料是一篇一個檔，這裡守著「合起來之後跟以前的單一檔案是同一回事」。
/// </summary>
[TestFixture]
public class GuideDataLoaderTests
{
    private string _root = "";

    /// <summary>每個測試自己一個暫存目錄，免得互相看到對方寫的檔。</summary>
    [SetUp]
    public void CreateDataDirectory()
    {
        _root = Path.Combine(Path.GetTempPath(), $"dae-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(_root, GuideDataLoader.EventsDirectoryName));
        Directory.CreateDirectory(Path.Combine(_root, GuideDataLoader.WuxueDirectoryName));
        Directory.CreateDirectory(Path.Combine(_root, GuideDataLoader.CompanionsDirectoryName));

        // 這幾個不是這組測試的主角，給最小的合法內容就好。武學與隊友跟事件走同一支
        // ReadDirectory，空目錄一樣會炸，所以各得放一筆進去。隊友一定要標路線，
        // 路線又得在 vocabulary 裡，所以 vocabulary 不能是空的。
        File.WriteAllText(
            Path.Combine(_root, GuideDataLoader.WuxueDirectoryName, "01.json"),
            """[{ "id": "測試劍法", "category": "劍法", "page": 1, "stars": 1, "power": 0, "source": "測試" }]""");
        File.WriteAllText(
            Path.Combine(_root, GuideDataLoader.CompanionsDirectoryName, "01.json"),
            """[{ "id": "測試隊友", "page": 1, "row": 1, "routes": ["破廟線"], "join": "測試" }]""");
        File.WriteAllText(Path.Combine(_root, GuideDataLoader.MoralityFileName), "[]");
        File.WriteAllText(Path.Combine(_root, GuideDataLoader.LoadoutFileName), "[]");
        File.WriteAllText(
            Path.Combine(_root, GuideDataLoader.VocabularyFileName),
            """{ "routes": ["破廟線"], "origins": [] }""");
    }

    [TearDown]
    public void RemoveDataDirectory() => Directory.Delete(_root, recursive: true);

    private string EventsPath(string fileName) =>
        Path.Combine(_root, GuideDataLoader.EventsDirectoryName, fileName);

    /// <summary>寫一篇的事件檔。order 要自己給，因為撞號本身就是驗證器擋的事情之一。</summary>
    private void WriteArticle(string fileName, params (string Id, int Order)[] events)
    {
        var body = string.Join(",\n", events.Select(e =>
            $$"""  { "id": "{{e.Id}}", "article": 1, "title": "測試", "kind": "取得", "order": {{e.Order}} }"""));

        File.WriteAllText(EventsPath(fileName), $"[\n{body}\n]\n");
    }

    private GuideDataset Load() => new GuideDataLoader().Load(_root);

    [Test]
    public void 每一篇的事件會合成同一份()
    {
        WriteArticle("00.json", ("a00-01", 10));
        WriteArticle("01.json", ("a01-01", 20), ("a01-02", 30));

        Assert.That(Load().Events.Select(e => e.Id), Is.EqualTo(new[] { "a00-01", "a01-01", "a01-02" }));
    }

    [Test]
    public void 檔名決定串接順序()
    {
        // 故意先寫後面那篇：不然這條有可能只是剛好吃到檔案系統的回傳順序而通過
        WriteArticle("10.json", ("a10-01", 100));
        WriteArticle("02.json", ("a02-01", 20));

        Assert.That(Load().Events.Select(e => e.Id), Is.EqualTo(new[] { "a02-01", "a10-01" }));
    }

    [Test]
    public void 跨檔重複的_id_一樣擋得下來()
    {
        // 拆檔之後最容易犯的錯：拿上一篇當範本複製，忘了把 id 改掉
        WriteArticle("06.json", ("a06-01", 10));
        WriteArticle("07.json", ("a06-01", 20));

        var ex = Assert.Throws<GuideDataException>(() => Load());

        Assert.That(ex!.Message, Does.Contain("a06-01"));
    }

    [Test]
    public void 某一篇的_JSON_壞了要講得出是哪一篇()
    {
        // 拆檔的意義有一半在這裡：錯誤訊息要指到那一篇，而不是一個兩萬行檔案的行號
        WriteArticle("06.json", ("a06-01", 10));
        File.WriteAllText(EventsPath("07.json"), """[{ "id": """);

        var ex = Assert.Throws<GuideDataException>(() => Load());

        Assert.That(ex!.Message, Does.Contain("07.json"));
    }

    [Test]
    public void 事件目錄不見了要說是哪個目錄()
    {
        Directory.Delete(Path.Combine(_root, GuideDataLoader.EventsDirectoryName));

        var ex = Assert.Throws<DirectoryNotFoundException>(() => Load());

        Assert.That(ex!.Message, Does.Contain(GuideDataLoader.EventsDirectoryName));
    }

    [Test]
    public void 事件目錄是空的就直接炸()
    {
        // 零筆事件的話每一條驗證規則都是「對每一筆事件」，全部自動通過。站照樣起得來，
        // 只是待辦永遠是空的——那比開不起來難查得多。
        var ex = Assert.Throws<GuideDataException>(() => Load());

        Assert.That(ex!.Message, Does.Contain("一個 .json 都沒有"));
    }
}
