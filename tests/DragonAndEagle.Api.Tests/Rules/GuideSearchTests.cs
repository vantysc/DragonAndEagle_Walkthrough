using DragonAndEagle.Api.Data;
using DragonAndEagle.Api.Models;
using DragonAndEagle.Api.Rules;

namespace DragonAndEagle.Api.Tests.Rules;

/// <summary>
/// 搜尋的切段與比對。
/// </summary>
/// <remarks>
/// 這裡測的幾乎都是「不該出現什麼」：純圖片段落、地點標記本身。搜出來太多跟搜不到
/// 一樣沒用，而多出來的噪音不會有任何例外，只會讓人覺得這個搜尋不準。
/// </remarks>
[TestFixture]
public class GuideSearchTests
{
    private string _directory = null!;

    private const string Sample = """
        ---
        title: 第 4 篇 江南
        images: 2
        ---

        ~收江南鬼手朱謙

        去王公廟觸發鬼手劇情

        ![Image 16](img/04/016.jpg)

        繼續跟鬼手對話 這裡他送我們神器妙手空空

        ![Image 17](img/04/017.jpg)
        ![Image 18](img/04/018.jpg)

        ~襄陽城

        趕緊學上 這個是全收集必備
        """;

    [OneTimeSetUp]
    public void SetUp()
    {
        _directory = Path.Combine(Path.GetTempPath(), $"dae-search-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_directory);
        File.WriteAllText(Path.Combine(_directory, "04.md"), Sample);
    }

    [OneTimeTearDown]
    public void TearDown() => Directory.Delete(_directory, recursive: true);

    private GuideSearch Search(GuideDataset? dataset = null) =>
        new(dataset ?? GuideDataset.Empty, ArticleLibrary.LoadFrom(_directory));

    // 每次都建一個新的，不要 `GuideDataset.Empty with { ... }`：InOrder 是 `field ??=` 快取的，
    // 而 record 的 with 會連backing field 一起拷貝——共用的 Empty 一旦被誰讀過一次，
    // 之後所有 with 出來的複本都會拿到那份空清單。
    private static GuideDataset Dataset(
        IEnumerable<GuideEvent> events,
        IEnumerable<LoadoutItem>? loadout = null) =>
        new([.. events], [], GuideVocabulary.Empty) { Loadout = [.. loadout ?? []] };

    private static GuideDataset Dataset(params GuideEvent[] events) => Dataset(events, null);

    [Test]
    public void 命中的段落帶得出篇名與地點麵包屑()
    {
        var hit = Search().Search("妙手空空").Articles.Single();

        Assert.Multiple(() =>
        {
            Assert.That(hit.Article, Is.EqualTo(4));
            Assert.That(hit.ArticleTitle, Is.EqualTo("第 4 篇 江南"));
            Assert.That(hit.Location, Is.EqualTo("收江南鬼手朱謙"));
            Assert.That(hit.Text, Does.StartWith("繼續跟鬼手對話"));
        });
    }

    [Test]
    public void 地點換了之後的段落跟著換麵包屑()
    {
        var hit = Search().Search("全收集必備").Articles.Single();

        Assert.That(hit.Location, Is.EqualTo("襄陽城"));
    }

    [Test]
    public void 純圖片的段落不算命中()
    {
        // 不擋的話，搜「img」或任何一個數字都會把整篇的圖列出來
        var results = Search().Search("img");

        Assert.That(results.Articles, Is.Empty);
    }

    [Test]
    public void 地點標記本身也搜得到_但回的是它底下的內容()
    {
        // 「~襄陽城」那一行不是內容，可是搜地名的人要的正是那一段底下的東西
        var hits = Search().Search("襄陽城").Articles;

        Assert.That(hits.Select(h => h.Text), Is.EqualTo(new[] { "趕緊學上 這個是全收集必備" }));
    }

    [Test]
    public void 空字串回空結果而不是整包語料()
    {
        var results = Search().Search("  ");

        Assert.Multiple(() =>
        {
            Assert.That(results.Articles, Is.Empty);
            Assert.That(results.Events, Is.Empty);
            Assert.That(results.Loadout, Is.Empty);
        });
    }

    [Test]
    public void 事件搜得到標題以外的欄位()
    {
        var dataset = Dataset(
            GuideEventBuilder.An("e1").Titled("撿東西").Noting("記得帶火摺子"),
            GuideEventBuilder.An("e2").Titled("跳過"),
            GuideEventBuilder.An("e3").Titled("岔路").Choosing(
                new GuideChoice { Text = "選 1", Unlocks = ["火摺子"] }));

        var ids = Search(dataset).Search("火摺子").Events.Select(e => e.Id);

        Assert.That(ids, Is.EquivalentTo(new[] { "e1", "e3" }));
    }

    [Test]
    public void 配裝搜得到特性與說明()
    {
        var dataset = Dataset(
            [GuideEventBuilder.An("e1")],
            [
                new LoadoutItem
                {
                    Id = "七星劍法",
                    Category = LoadoutCategory.武功,
                    FromEvent = "e1",
                    Trait = "七星劍意：劍法傷害 +10",
                    Advice = "前期主力",
                },
            ]);

        Assert.Multiple(() =>
        {
            Assert.That(Search(dataset).Search("劍意").Loadout, Has.Count.EqualTo(1));
            Assert.That(Search(dataset).Search("前期主力").Loadout, Has.Count.EqualTo(1));
            Assert.That(Search(dataset).Search("沒這東西").Loadout, Is.Empty);
        });
    }

    [Test]
    public void 英數不分大小寫()
    {
        var dataset = Dataset(GuideEventBuilder.An("e1").Titled("BOSS 戰"));

        Assert.That(Search(dataset).Search("boss").Events, Has.Count.EqualTo(1));
    }

    [Test]
    public void CRLF_的原文照樣切得開()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"dae-search-crlf-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, "04.md"), Sample.ReplaceLineEndings("\r\n"));

        try
        {
            var hits = new GuideSearch(GuideDataset.Empty, ArticleLibrary.LoadFrom(directory))
                .Search("鬼手").Articles;

            // 切不開的話整篇會變成一段，命中數會是 1
            Assert.That(hits, Has.Count.EqualTo(2));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
