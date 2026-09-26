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
        IEnumerable<LoadoutItem> loadout) =>
        new([.. events], [], GuideVocabulary.Empty) { Loadout = [.. loadout] };

    private static GuideDataset CompanionsOf(params CompanionEntry[] companions) =>
        new([], [], GuideVocabulary.Empty) { Companions = companions };

    // 照 companions/10.json 的朱謙，另補一句 note 好測那一欄
    private static readonly CompanionEntry 朱謙 = new()
    {
        Id = "朱謙",
        Title = "江南鬼手",
        Aliases = ["鬼手"],
        Page = 10,
        Row = 1,
        Routes = ["破廟線"],
        Age = "20",
        Stance = "宋",
        Identity = "江南神偷、嘉興七俠之一",
        Bio = "自小與母親相依為命，因曾偷得東書林風眠說話裸衣美人圖而名噪江東。",
        Stats = new Dictionary<string, int> { ["等級"] = 20, ["盜術"] = 94 },
        Traits = [new CompanionTrait { Name = "進退有道", Effect = "擊殺敵人後額外移動1次" }],
        Wuxue = [new CompanionSkill { Stars = 3, Name = "妙手空空", Note = "收集神技！戰鬥中偷取敵人物品" }],
        Join = "雙主線-夜探黑風寨：到江夏渡口，幫江南鬼手趕雞選「圖利」，道德≤5邀請江南鬼手入隊。",
        Note = "江湖線-破廟大俠結局時會退出隊伍",
    };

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
            Assert.That(results.Loadout, Is.Empty);
            Assert.That(results.Wuxue, Is.Empty);
            Assert.That(results.Companions, Is.Empty);
        });
    }

    [Test]
    public void 隊友搜得到原文用的別名()
    {
        // 原文叫的是「鬼手」，圖鑑寫的是「朱謙」。稱號與入隊方法裡也寫著鬼手，
        // 所以先拿掉它們，確定接住的是別名那一欄。
        var dataset = CompanionsOf(朱謙 with { Title = null, Join = "到江夏渡口幫忙趕雞。" });

        Assert.That(Search(dataset).Search("鬼手").Companions.Select(c => c.Id), Is.EqualTo(new[] { "朱謙" }));
    }

    [Test]
    public void 隊友搜得到身份_小傳_特性_武功與入隊()
    {
        var search = Search(CompanionsOf(朱謙));

        Assert.Multiple(() =>
        {
            foreach (var query in new[] { "江南神偷", "裸衣美人圖", "進退有道", "額外移動", "妙手空空", "夜探黑風寨", "破廟大俠" })
            {
                Assert.That(search.Search(query).Companions, Has.Count.EqualTo(1), query);
            }
        });
    }

    [Test]
    public void 隊友的數值_年齡與立場不進搜尋()
    {
        // 一百人裡有 55 個立場是「宋」，數字更是人人都有——進來的話搜什麼都回半份名冊
        var search = Search(CompanionsOf(朱謙));

        Assert.Multiple(() =>
        {
            Assert.That(search.Search("宋").Companions, Is.Empty);
            Assert.That(search.Search("20").Companions, Is.Empty);
        });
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
        // 原文與說明裡的 BOSS 大小寫混著寫，打小寫的人也該找得到
        var dataset = Dataset(
            [GuideEventBuilder.An("e1")],
            [
                new LoadoutItem
                {
                    Id = "破軍槍法",
                    Category = LoadoutCategory.武功,
                    FromEvent = "e1",
                    Advice = "打 BOSS 用這個",
                },
            ]);

        Assert.That(Search(dataset).Search("boss").Loadout, Has.Count.EqualTo(1));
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
