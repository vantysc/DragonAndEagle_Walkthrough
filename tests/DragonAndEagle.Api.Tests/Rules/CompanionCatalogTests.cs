using DragonAndEagle.Api.Data;
using DragonAndEagle.Api.Models;
using DragonAndEagle.Api.Rules;

namespace DragonAndEagle.Api.Tests.Rules;

/// <summary>
/// 名冊接回事件的那一層。前端照 <see cref="CompanionJoin.Branch"/> 決定「已招募」要看勾了完成
/// 還是看記下的選擇，所以這裡守著它在每一種事件形狀上都說對。
/// </summary>
[TestFixture]
public class CompanionCatalogTests
{
    private static CompanionEntry Companion(params string[] joins) =>
        new() { Id = "上官楠", Page = 7, Row = 3, Routes = ["破廟線"], Join = "測試用", Joins = joins };

    private static CompanionCatalog CatalogOf(params GuideEvent[] events) =>
        new(new GuideDataset(events, [], GuideVocabulary.Empty));

    [Test]
    public void 只有一個選項的事件不算分歧()
    {
        // 勾了完成就等於拿到，不必再問玩家選了哪一個
        var catalog = CatalogOf(GuideEventBuilder.An("a07-20").At(10)
            .Choosing(new GuideChoice { Text = "邀請入隊", Unlocks = ["上官楠入隊"] }));

        Assert.That(catalog.JoinsOf(Companion("上官楠入隊")).Single().Branch, Is.False);
    }

    [Test]
    public void 有選項給不到的就是分歧()
    {
        // 照 events/10.json 的 a10-17：三選一，救夜妹子或童老大才讓上官楠在白鹿洞歸隊。
        // 這種要看玩家記下的選擇，勾了完成不算數。
        var catalog = CatalogOf(GuideEventBuilder.An("a10-17").At(10).Choosing(
            new GuideChoice { Text = "救鬼面書生", Unlocks = ["拜師東書的前置"] },
            new GuideChoice { Text = "救夜妹子", Unlocks = ["夜遊狐入隊", "上官楠白鹿洞歸隊"] },
            new GuideChoice { Text = "救童老大", Unlocks = ["童養吾入隊", "上官楠白鹿洞歸隊"] }));

        var joins = catalog.JoinsOf(Companion("上官楠白鹿洞歸隊"));

        Assert.Multiple(() =>
        {
            // 兩個選項給同一樣東西，那則事件也只列一次
            Assert.That(joins, Has.Count.EqualTo(1));
            Assert.That(joins[0].Branch, Is.True);
        });
    }

    [Test]
    public void 每個選項都給得到的不算分歧()
    {
        // 選項數本身說明不了什麼：兩條都給，選哪條都拿得到
        var catalog = CatalogOf(GuideEventBuilder.An("a07-20").At(10).Choosing(
            new GuideChoice { Text = "好言相勸", Unlocks = ["上官楠入隊"] },
            new GuideChoice { Text = "打一架", Unlocks = ["上官楠入隊", "打狗棒法"] }));

        Assert.That(catalog.JoinsOf(Companion("上官楠入隊")).Single().Branch, Is.False);
    }

    [Test]
    public void 同一個字串落在兩則事件上時兩則都收_照攻略順序()
    {
        // 玩家走到的是哪一則，勾到的就是哪一則
        var catalog = CatalogOf(
            GuideEventBuilder.An("a14-26").At(200)
                .Choosing(new GuideChoice { Text = "歸隊", Unlocks = ["上官楠白鹿洞歸隊"] }),
            GuideEventBuilder.An("a11-30").At(100)
                .Choosing(new GuideChoice { Text = "歸隊", Unlocks = ["上官楠白鹿洞歸隊"] }));

        Assert.That(
            catalog.JoinsOf(Companion("上官楠白鹿洞歸隊")).Select(j => j.EventId),
            Is.EqualTo(new[] { "a11-30", "a14-26" }));
    }

    [Test]
    public void 入隊與歸隊各自解析出落在哪一則()
    {
        var catalog = CatalogOf(
            GuideEventBuilder.An("a07-20").At(10).FromArticle(7).Titled("上官楠入隊")
                .Choosing(new GuideChoice { Text = "邀請", Unlocks = ["上官楠入隊"] }),
            GuideEventBuilder.An("a11-30").At(20).FromArticle(11).Titled("白鹿洞書院")
                .Choosing(new GuideChoice { Text = "歸隊", Unlocks = ["上官楠白鹿洞歸隊"] }));

        var joins = catalog.JoinsOf(Companion("上官楠入隊", "上官楠白鹿洞歸隊"));

        Assert.That(joins, Is.EqualTo(new[]
        {
            new CompanionJoin("上官楠入隊", "a07-20", "上官楠入隊", 7, Branch: false),
            new CompanionJoin("上官楠白鹿洞歸隊", "a11-30", "白鹿洞書院", 11, Branch: false),
        }));
    }

    [Test]
    public void 沒有事件給得到的字串就沒有入隊事件()
    {
        // 驗證器會先擋下來；這裡只保證沒過驗證的資料不會讓它炸
        var catalog = CatalogOf(GuideEventBuilder.An("a07-20").At(10));

        Assert.That(catalog.JoinsOf(Companion("上官楠入隊")), Is.Empty);
    }

    [Test]
    public void 推薦解析得出事件標題與篇號()
    {
        var catalog = CatalogOf(GuideEventBuilder.An("a01-31").At(10).FromArticle(1).Titled("江夏渡口酒樓"));

        var companion = Companion() with
        {
            Recommend = new CompanionRecommend { Quote = "夜妹子其實挺好用", Event = "a01-31" },
        };

        Assert.That(
            catalog.SourceOf(companion),
            Is.EqualTo(new CompanionSource("夜妹子其實挺好用", "a01-31", "江夏渡口酒樓", 1)));
    }

    [Test]
    public void 沒有推薦的就是_null()
    {
        var catalog = CatalogOf(GuideEventBuilder.An("a01-31").At(10));

        Assert.That(catalog.SourceOf(Companion()), Is.Null);
    }
}
