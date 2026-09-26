using DragonAndEagle.Api.Data;
using DragonAndEagle.Api.Models;
using DragonAndEagle.Api.Rules;

namespace DragonAndEagle.Api.Tests.Data;

[TestFixture]
public class GuideDataValidatorTests
{
    private static MoralityCheckpoint Checkpoint(string id, string target) =>
        new() { Id = id, Label = "測試檢查點", Order = 10, Target = target };

    /// <summary>
    /// 詞彙表照單全收事件裡出現過的路線與出身。
    /// </summary>
    /// <remarks>
    /// 這樣測別條規則時不會被詞彙表擋住。要測詞彙表本身的，用下面那個吃 <see cref="GuideVocabulary"/>
    /// 的多載，明白寫出「這份清單裡沒有那個名字」。
    /// </remarks>
    private static GuideVocabulary VocabularyFor(IEnumerable<GuideEvent> events)
    {
        var list = events.ToList();
        return new GuideVocabulary
        {
            Routes =
            [
                .. list.SelectMany(e => e.Routes)
                    .Concat(list.SelectMany(e => e.Choices).Select(c => c.Route).OfType<string>())
                    .Distinct(),
            ],
            Origins = [.. list.Select(e => e.OriginExclusive).OfType<string>().Distinct()],
        };
    }

    private static GuideDataset DatasetOf(params GuideEvent[] events) =>
        new(events, [], VocabularyFor(events));

    private static GuideDataset DatasetOf(GuideVocabulary vocabulary, params GuideEvent[] events) =>
        new(events, [], vocabulary);

    private static GuideDataset DatasetOf(params MoralityCheckpoint[] checkpoints) =>
        new([], checkpoints, GuideVocabulary.Empty);

    [Test]
    public void 正常的資料沒有問題()
    {
        var dataset = new GuideDataset(
            [GuideEventBuilder.An("a01-01").At(10), GuideEventBuilder.An("a01-02").At(20)],
            [Checkpoint("m01", "道德≤5")],
            GuideVocabulary.Empty);

        Assert.That(GuideDataValidator.Validate(dataset), Is.Empty);
    }

    [Test]
    public void 事件_id_重複時會被抓出來()
    {
        var dataset = DatasetOf(
            GuideEventBuilder.An("a01-01").At(10),
            GuideEventBuilder.An("a01-01").At(20));

        Assert.That(GuideDataValidator.Validate(dataset), Has.One.Contains("a01-01").And.One.Contains("重複"));
    }

    [Test]
    public void 順序撞號時會被抓出來()
    {
        var dataset = DatasetOf(
            GuideEventBuilder.An("a01-01").At(10),
            GuideEventBuilder.An("a01-02").At(10));

        var problems = GuideDataValidator.Validate(dataset);

        Assert.That(problems, Has.One.Contains("順序 10").And.One.Contains("a01-01").And.One.Contains("a01-02"));
    }

    [Test]
    public void 沒標_kind_的事件會被抓出來()
    {
        // 謄寫時漏標一筆，那件事會從待辦上靜靜消失，玩家不會知道自己少看到什麼。
        // 所以寧可整站起不來，也不要讓它有預設值。
        var dataset = DatasetOf(new GuideEvent { Id = "a01-01", Title = "沒分級的事件", Order = 10 });

        Assert.That(
            GuideDataValidator.Validate(dataset),
            Has.One.Contains("a01-01").And.One.Contains("kind"));
    }

    [Test]
    public void 看不懂的條件字串會被抓出來()
    {
        var dataset = DatasetOf(GuideEventBuilder.An("a01-01").At(10).Requiring("輕功很高"));

        Assert.That(GuideDataValidator.Validate(dataset), Has.One.Contains("輕功很高"));
    }

    [Test]
    public void 合法的條件字串不會被誤報()
    {
        var dataset = DatasetOf(GuideEventBuilder.An("a01-01").At(10).Requiring("輕功≥30", "道德≤5"));

        Assert.That(GuideDataValidator.Validate(dataset), Is.Empty);
    }

    [Test]
    public void 一個事件有兩個推薦選項時會被抓出來()
    {
        var dataset = DatasetOf(new GuideEvent
        {
            Id = "a01-01",
            Title = "測試事件",
            Kind = EventKind.取得,
            Order = 10,
            Choices =
            [
                new GuideChoice { Text = "甲", Recommended = true },
                new GuideChoice { Text = "乙", Recommended = true },
            ],
        });

        Assert.That(GuideDataValidator.Validate(dataset), Has.One.Contains("推薦選項"));
    }

    [Test]
    public void 選項鎖掉不存在的事件時會被抓出來()
    {
        var dataset = DatasetOf(
            GuideEventBuilder.An("a00-05").At(10).Choosing(
                new GuideChoice { Text = "童子身", LocksEvents = ["a02-13"] }),
            GuideEventBuilder.An("a02-31").At(20));

        Assert.That(GuideDataValidator.Validate(dataset), Has.One.Contains("a02-13"));
    }

    [Test]
    public void 選項鎖掉的事件真的存在時不會被誤報()
    {
        var dataset = DatasetOf(
            GuideEventBuilder.An("a00-05").At(10).Choosing(
                new GuideChoice { Text = "童子身", LocksEvents = ["a02-31"] }),
            GuideEventBuilder.An("a02-31").At(20));

        Assert.That(GuideDataValidator.Validate(dataset), Is.Empty);
    }

    [Test]
    public void 鎖掉的東西沒有任何選項拿得到時會被抓出來()
    {
        // 開與鎖是兩邊各自手打的中文字，錯字只會出現在其中一邊——「入對」不是「入隊」
        var dataset = DatasetOf(
            GuideEventBuilder.An("a05-59").At(10).Choosing(
                new GuideChoice { Text = "帶走孫姑", Unlocks = ["孫姑入隊"] },
                new GuideChoice { Text = "學廚娘劍法", Locks = ["孫姑入對"] }));

        Assert.That(GuideDataValidator.Validate(dataset), Has.One.Contains("孫姑入對"));
    }

    [Test]
    public void 鎖掉的東西在別的事件拿得到時不會被誤報()
    {
        // 對得上的兩邊不必在同一個事件裡：a01-42 鎖掉的夜妹子是 a01-31 給的
        var dataset = DatasetOf(
            GuideEventBuilder.An("a01-31").At(10).Choosing(
                new GuideChoice { Text = "帶她走", Unlocks = ["夜妹子"] }),
            GuideEventBuilder.An("a01-42").At(20).Choosing(
                new GuideChoice { Text = "江湖線", Locks = ["夜妹子"] }));

        Assert.That(GuideDataValidator.Validate(dataset), Is.Empty);
    }

    [Test]
    public void 敘述裡提到不存在的事件編號時會被抓出來()
    {
        // 前置隔了好幾篇時會直接在 note 裡寫 id。那是純敘述，沒有程式會解讀它——
        // 謄錯一個數字就靜靜指向空氣，玩家照著回頭找卻找不到那件事。
        var dataset = DatasetOf(
            GuideEventBuilder.An("a06-42").At(10).Noting("這顆是後面衡山派要給小宮老婆的（a06-15）"),
            GuideEventBuilder.An("a06-51").At(20));

        Assert.That(GuideDataValidator.Validate(dataset), Has.One.Contains("a06-15"));
    }

    [Test]
    public void 警告與選項說明裡的事件編號一樣要對得上()
    {
        var dataset = DatasetOf(
            GuideEventBuilder.An("a06-25").At(10)
                .Warning("還要先拿到枯骨大師的認可（a06-99）")
                .Choosing(new GuideChoice { Text = "學", Note = "前置見 a06-98" }));

        Assert.That(
            GuideDataValidator.Validate(dataset),
            Has.One.Contains("a06-99").And.One.Contains("a06-98"));
    }

    [Test]
    public void 敘述裡提到的事件真的存在時不會被誤報()
    {
        var dataset = DatasetOf(
            GuideEventBuilder.An("a06-42").At(10).Noting("這顆是後面衡山派要給小宮老婆的（a06-51）"),
            GuideEventBuilder.An("a06-51").At(20));

        Assert.That(GuideDataValidator.Validate(dataset), Is.Empty);
    }

    [Test]
    public void 事件標了詞彙表裡沒有的路線時會被抓出來()
    {
        var vocabulary = new GuideVocabulary { Routes = ["江湖線"] };
        var dataset = DatasetOf(vocabulary, GuideEventBuilder.An("a01-43").At(10).OnRoute("江湖缐"));

        Assert.That(GuideDataValidator.Validate(dataset), Has.One.Contains("江湖缐"));
    }

    [Test]
    public void 選項選了詞彙表裡沒有的路線時會被抓出來()
    {
        var vocabulary = new GuideVocabulary { Routes = ["江湖線", "羽衣線"] };
        var dataset = DatasetOf(
            vocabulary,
            GuideEventBuilder.An("a01-42").At(10).Choosing(
                new GuideChoice { Text = "羽衣線", Route = "羽衣缐" }));

        Assert.That(GuideDataValidator.Validate(dataset), Has.One.Contains("羽衣缐"));
    }

    [Test]
    public void 事件限定了詞彙表裡沒有的出身時會被抓出來()
    {
        var vocabulary = new GuideVocabulary { Origins = ["少室山孤兒"] };
        var dataset = DatasetOf(
            vocabulary,
            GuideEventBuilder.An("a00-02").At(10).ExclusiveToOrigin("少林寺孤兒"));

        Assert.That(GuideDataValidator.Validate(dataset), Has.One.Contains("少林寺孤兒"));
    }

    [Test]
    public void 路線專屬事件排在決定那條路線的分歧之前時會被抓出來()
    {
        // 過濾器只看 Routes；專屬事件排在分歧前面，代表玩家還沒選就先被列進待辦（或先被濾掉）
        var dataset = DatasetOf(
            GuideEventBuilder.An("a01-31").At(310).OnRoute("羽衣線"),
            GuideEventBuilder.An("a01-42").At(420).Choosing(
                new GuideChoice { Text = "羽衣線", Route = "羽衣線" }));

        Assert.That(GuideDataValidator.Validate(dataset), Has.One.Contains("a01-31").And.One.Contains("420"));
    }

    [Test]
    public void 路線專屬事件排在分歧之後時不會被誤報()
    {
        var dataset = DatasetOf(
            GuideEventBuilder.An("a01-42").At(420).Choosing(
                new GuideChoice { Text = "江湖線", Route = "江湖線" }),
            GuideEventBuilder.An("a01-43").At(430).OnRoute("江湖線"));

        Assert.That(GuideDataValidator.Validate(dataset), Is.Empty);
    }

    [Test]
    public void 還沒謄到分歧的路線不會被當成排序問題()
    {
        // 謄寫是一篇一篇來的：路線名先進詞彙表、專屬事件先進資料，決定它的分歧可能還在後面幾篇。
        // 沒有分歧可比就不該報，否則謄到一半整個站起不來。
        var vocabulary = new GuideVocabulary { Routes = ["衡山線"] };
        var dataset = DatasetOf(vocabulary, GuideEventBuilder.An("a15-01").At(10).OnRoute("衡山線"));

        Assert.That(GuideDataValidator.Validate(dataset), Is.Empty);
    }

    [Test]
    public void 道德檢查點寫成別的屬性時會被抓出來()
    {
        // 悟性≤5 是合法的條件字串，但道德時間軸只拿玩家的道德去比，這樣寫等於永遠不會成立
        var dataset = DatasetOf(Checkpoint("m01", "悟性≤5"));

        Assert.That(GuideDataValidator.Validate(dataset), Has.One.Contains("悟性≤5"));
    }

    [Test]
    public void 道德檢查點語法錯誤時只報一次()
    {
        var dataset = DatasetOf(Checkpoint("m01", "道德要低"));

        Assert.That(GuideDataValidator.Validate(dataset), Has.Exactly(1).Contains("道德要低"));
    }

    [Test]
    public void 檢查點的變體掛在沒人給得到的東西上時會被抓出來()
    {
        // 跟 locks 同一道防線：對不上的話那個變體永遠不會命中，而畫面上什麼都不會說
        var giver = GuideEventBuilder.An("a11-37").At(10)
            .Choosing(new GuideChoice { Text = "選冷漠", Unlocks = ["木晚風告白"] });
        var checkpoint = Checkpoint("m12", "道德≥34") with
        {
            Variants = [new MoralityVariant { WhenUnlocked = "木晚風表白", Target = "道德≥33" }],
        };

        var dataset = new GuideDataset([giver], [checkpoint], GuideVocabulary.Empty);

        Assert.That(GuideDataValidator.Validate(dataset), Has.One.Contains("木晚風表白"));
    }

    [Test]
    public void 檢查點的變體對得上時沒有問題()
    {
        var giver = GuideEventBuilder.An("a11-37").At(10)
            .Choosing(new GuideChoice { Text = "選冷漠", Unlocks = ["木晚風告白"] });
        var checkpoint = Checkpoint("m12", "道德≥34") with
        {
            Variants = [new MoralityVariant { WhenUnlocked = "木晚風告白", Target = "道德≥33" }],
        };

        var dataset = new GuideDataset([giver], [checkpoint], GuideVocabulary.Empty);

        Assert.That(GuideDataValidator.Validate(dataset), Is.Empty);
    }

    [Test]
    public void 變體的目標寫成別的屬性時會被抓出來()
    {
        var giver = GuideEventBuilder.An("a11-37").At(10)
            .Choosing(new GuideChoice { Text = "選冷漠", Unlocks = ["木晚風告白"] });
        var checkpoint = Checkpoint("m12", "道德≥34") with
        {
            Variants = [new MoralityVariant { WhenUnlocked = "木晚風告白", Target = "悟性≥33" }],
        };

        var dataset = new GuideDataset([giver], [checkpoint], GuideVocabulary.Empty);

        Assert.That(GuideDataValidator.Validate(dataset), Has.One.Contains("悟性≥33"));
    }

    [Test]
    public void 兩個變體掛在同一項上時會被抓出來()
    {
        var giver = GuideEventBuilder.An("a11-37").At(10)
            .Choosing(new GuideChoice { Text = "選冷漠", Unlocks = ["木晚風告白"] });
        var checkpoint = Checkpoint("m12", "道德≥34") with
        {
            Variants =
            [
                new MoralityVariant { WhenUnlocked = "木晚風告白", Target = "道德≥33" },
                new MoralityVariant { WhenUnlocked = "木晚風告白", Target = "道德≥32" },
            ],
        };

        var dataset = new GuideDataset([giver], [checkpoint], GuideVocabulary.Empty);

        Assert.That(GuideDataValidator.Validate(dataset), Has.One.Contains("永遠輪不到"));
    }

    [Test]
    public void 圖片不存在時會被抓出來()
    {
        var root = Directory.CreateTempSubdirectory().FullName;
        try
        {
            var dataset = DatasetOf(new GuideEvent
            {
                Id = "a01-01",
                Title = "測試事件",
                Kind = EventKind.取得,
                Order = 10,
                Images = ["img/01/沒這張.jpg"],
            });

            Assert.That(GuideDataValidator.Validate(dataset, root), Has.One.Contains("沒這張.jpg"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Test]
    public void 圖片存在時不會被誤報()
    {
        var root = Directory.CreateTempSubdirectory().FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(root, "img", "01"));
            File.WriteAllText(Path.Combine(root, "img", "01", "001.jpg"), "");

            var dataset = DatasetOf(new GuideEvent
            {
                Id = "a01-01",
                Title = "測試事件",
                Kind = EventKind.取得,
                Order = 10,
                Images = ["img/01/001.jpg"],
            });

            Assert.That(GuideDataValidator.Validate(dataset, root), Is.Empty);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Test]
    public void 沒給圖片根目錄時不檢查圖片()
    {
        var dataset = DatasetOf(new GuideEvent
        {
            Id = "a01-01",
            Title = "測試事件",
            Kind = EventKind.取得,
            Order = 10,
            Images = ["img/01/沒這張.jpg"],
        });

        Assert.That(GuideDataValidator.Validate(dataset, imageRoot: null), Is.Empty);
    }

    private static LoadoutItem Item(
        string id,
        string fromEvent = "a01-01",
        string[]? requires = null,
        string[]? routes = null) =>
        new()
        {
            Id = id,
            Category = LoadoutCategory.裝備,
            FromEvent = fromEvent,
            Requires = requires ?? [],
            Routes = routes ?? [],
            Advice = "測試用",
        };

    private static GuideDataset WithLoadout(GuideVocabulary vocabulary, params LoadoutItem[] loadout) =>
        new([GuideEventBuilder.An("a01-01").At(10)], [], vocabulary) { Loadout = loadout };

    private static GuideDataset WithLoadout(params LoadoutItem[] loadout) =>
        WithLoadout(GuideVocabulary.Empty, loadout);

    [Test]
    public void 正常的配裝資料沒有問題()
    {
        Assert.That(GuideDataValidator.Validate(WithLoadout(Item("緞面狐皮襖", requires: ["道德≤5"]))), Is.Empty);
    }

    [Test]
    public void 配裝項目重複時會被抓出來()
    {
        var dataset = WithLoadout(Item("緞面狐皮襖"), Item("緞面狐皮襖"));

        Assert.That(GuideDataValidator.Validate(dataset), Has.One.Contains("緞面狐皮襖").And.One.Contains("重複"));
    }

    [Test]
    public void 配裝指到不存在的事件時會被抓出來()
    {
        // 斷了的話玩家看到一件推薦裝備卻不知道去哪找，比不列還糟
        var dataset = WithLoadout(Item("緞面狐皮襖", fromEvent: "a99-99"));

        Assert.That(GuideDataValidator.Validate(dataset), Has.One.Contains("a99-99"));
    }

    [Test]
    public void 配裝的條件看不懂時會被抓出來()
    {
        var dataset = WithLoadout(Item("緞面狐皮襖", requires: ["道德很低"]));

        Assert.That(GuideDataValidator.Validate(dataset), Has.One.Contains("道德很低"));
    }

    [Test]
    public void 配裝標了詞彙表沒有的路線時會被抓出來()
    {
        var vocabulary = new GuideVocabulary { Routes = ["江湖線"], Origins = [] };
        var dataset = WithLoadout(vocabulary, Item("羽衣寶典", routes: ["羽衣缐"]));

        Assert.That(GuideDataValidator.Validate(dataset), Has.One.Contains("羽衣缐"));
    }

    private static WuxueEntry Wuxue(
        string id,
        int? stars = 5,
        int? power = 200,
        string[]? requires = null,
        int page = 1,
        bool implemented = true) =>
        new()
        {
            Id = id,
            Category = WuxueCategory.劍法,
            Page = page,
            Stars = stars,
            Power = power,
            Requires = requires ?? [],
            Source = "測試用",
            Implemented = implemented,
        };

    private static GuideDataset WithWuxue(params WuxueEntry[] wuxue) =>
        new([GuideEventBuilder.An("a01-01").At(10)], [], GuideVocabulary.Empty) { Wuxue = wuxue };

    [Test]
    public void 正常的武學資料沒有問題()
    {
        Assert.That(GuideDataValidator.Validate(WithWuxue(Wuxue("太玄劍法", requires: ["劍法≥180", "悟性<5"]))), Is.Empty);
    }

    [Test]
    public void 武學重複時會被抓出來()
    {
        // 一頁一個檔，最容易犯的錯是同一列謄兩次（分類跨頁時前一頁的尾巴又抄了一次）
        var dataset = WithWuxue(Wuxue("太玄劍法", page: 3), Wuxue("太玄劍法", page: 4));

        Assert.That(GuideDataValidator.Validate(dataset), Has.One.Contains("太玄劍法").And.One.Contains("重複"));
    }

    [Test]
    public void 星級超出範圍時會被抓出來()
    {
        // 原表只到 10。看到 50 多半是把威力那欄看串行了。
        var dataset = WithWuxue(Wuxue("太玄劍法", stars: 50));

        Assert.That(GuideDataValidator.Validate(dataset), Has.One.Contains("太玄劍法").And.One.Contains("50"));
    }

    [Test]
    public void 已實裝卻沒有星級或威力時會被抓出來()
    {
        // 心法的威力是 0 而不是留空。留空代表那一格根本沒謄，列表頁只會顯示一個「—」，
        // 看起來跟心法一模一樣——沒有這條就查不出來。
        var dataset = WithWuxue(Wuxue("太玄劍法", stars: null, power: null));

        Assert.That(GuideDataValidator.Validate(dataset), Has.Exactly(2).Contains("太玄劍法"));
    }

    [Test]
    public void 未實裝的那幾部不必有星級與威力()
    {
        // 整列都是「?」的那種。反過來羅雀步是未實裝卻有完整數據，所以不能倒過來要求它留空。
        var dataset = WithWuxue(
            Wuxue("凌雁功", stars: null, power: null, implemented: false),
            Wuxue("羅雀步", stars: 6, power: 0, implemented: false));

        Assert.That(GuideDataValidator.Validate(dataset), Is.Empty);
    }

    [Test]
    public void 武學的條件打壞比較式時會被抓出來()
    {
        // 「劍法≥16O」——O 是英文字母。只差一個字，那部武學就永遠算不進「目前可學」。
        var dataset = WithWuxue(Wuxue("太玄劍法", requires: ["劍法≥16O"]));

        Assert.That(GuideDataValidator.Validate(dataset), Has.One.Contains("劍法≥16O"));
    }

    [Test]
    public void 沒有數值的前提不會被誤報()
    {
        // 跟配裝表刻意不同：這一欄本來就混了兩種寫法，「特性·佛家根基」是合法內容，
        // 不是打錯的「佛家根基≥1」。沒有比較符號就當它是敘述，照登不算帳。
        var dataset = WithWuxue(Wuxue("易筋經", requires: ["特性·佛家根基", "限女子修煉", "臂力30"]));

        Assert.That(GuideDataValidator.Validate(dataset), Is.Empty);
    }

    [Test]
    public void 武學頁碼超出原表範圍時會被抓出來()
    {
        var dataset = WithWuxue(Wuxue("太玄劍法", page: 28));

        Assert.That(GuideDataValidator.Validate(dataset), Has.One.Contains("28"));
    }

    private static CompanionEntry Companion(
        string id,
        int page = 1,
        int row = 1,
        string[]? routes = null,
        string join = "測試用",
        string[]? joins = null) =>
        new()
        {
            Id = id,
            Page = page,
            Row = row,
            Routes = routes ?? ["羽衣線"],
            Join = join,
            Joins = joins ?? [],
        };

    /// <summary>照 companions/04.json 那筆謄的，每一欄都填：正常資料那條要它一欄不漏地過。</summary>
    private static CompanionEntry 夜希夷 =>
        Companion("夜希夷", page: 4, row: 3, joins: ["夜妹子", "夜遊狐入隊"]) with
        {
            Title = "夜遊狐",
            Aliases = ["夜妹子", "阿狐"],
            Stats = new Dictionary<string, int> { ["等級"] = 9, ["內力"] = 588, ["暗器"] = 78 },
            Traits = [new CompanionTrait { Name = "遊狐藏身", Effect = "無視阻擋" }],
            Wuxue = [new CompanionSkill { Stars = 3, Name = "羽衣刀法" }],
            Recommend = new CompanionRecommend { Quote = "夜妹子其實挺好用", Event = "a01-31" },
        };

    /// <summary>
    /// 夜希夷的兩個 unlock 各由一個選項給，推薦引文寫在 note 裡；兩位劍神那句只寫在標題上。
    /// </summary>
    private static GuideDataset WithCompanions(params CompanionEntry[] companions) =>
        new(
            [
                GuideEventBuilder.An("a01-31").At(10)
                    .Noting("夜妹子其實挺好用，這條攻略選救她。")
                    .Choosing(
                        new GuideChoice { Text = "帶她走", Unlocks = ["夜妹子"] },
                        new GuideChoice { Text = "對話", Unlocks = ["夜遊狐入隊"] }),
                GuideEventBuilder.An("a14-21").At(20).Titled("還可以邀請二位入隊：頂級打手 ×2"),
            ],
            [],
            new GuideVocabulary { Routes = ["羽衣線", "破廟線"], Origins = [] })
        {
            Companions = companions,
        };

    [Test]
    public void 正常的隊友資料沒有問題()
    {
        Assert.That(GuideDataValidator.Validate(WithCompanions(夜希夷)), Is.Empty);
    }

    [Test]
    public void 隊友重複時會被抓出來()
    {
        var dataset = WithCompanions(Companion("夜希夷", row: 1), Companion("夜希夷", row: 2));

        Assert.That(GuideDataValidator.Validate(dataset), Has.One.Contains("夜希夷").And.One.Contains("重複"));
    }

    [Test]
    public void 兩個人擠在同一格時會被抓出來()
    {
        // 圖示是照（頁, 列）那一格裁的，其中一個人會拿到別人的臉
        var dataset = WithCompanions(Companion("夜希夷", page: 4, row: 3), Companion("童養吾", page: 4, row: 3));

        Assert.That(
            GuideDataValidator.Validate(dataset),
            Has.One.Contains("第 4 張表第 3 列").And.One.Contains("夜希夷、童養吾"));
    }

    [Test]
    public void 頁碼與列號超出原表範圍時會被抓出來()
    {
        var dataset = WithCompanions(Companion("夜希夷", page: 16), Companion("童養吾", row: 0));

        Assert.That(GuideDataValidator.Validate(dataset), Has.One.Contains("頁碼 16").And.One.Contains("列號是 0"));
    }

    [Test]
    public void 沒寫入隊方法時會被抓出來()
    {
        var dataset = WithCompanions(Companion("夜希夷", join: " "));

        Assert.That(GuideDataValidator.Validate(dataset), Has.One.Contains("沒有寫入隊方法"));
    }

    [Test]
    public void 沒標路線或路線打錯字時會被抓出來()
    {
        // 「缐」是「線」的異體，肉眼幾乎看不出來，路線篩選卻會把這個人漏掉
        var dataset = WithCompanions(
            Companion("夜希夷", routes: []),
            Companion("童養吾", row: 2, routes: ["羽衣缐"]));

        Assert.That(GuideDataValidator.Validate(dataset), Has.One.Contains("沒有標路線").And.One.Contains("羽衣缐"));
    }

    [Test]
    public void 數值欄名沒轉成繁體時會被抓出來()
    {
        // 原表是簡體。「内力」跟「內力」只差一筆，畫面會照樣把錯字顯示出來。
        var dataset = WithCompanions(夜希夷 with
        {
            Stats = new Dictionary<string, int> { ["等級"] = 9, ["内力"] = 588 },
        });

        Assert.That(GuideDataValidator.Validate(dataset), Has.One.Contains("「内力」"));
    }

    [Test]
    public void 武功星級超出範圍時會被抓出來()
    {
        var dataset = WithCompanions(夜希夷 with { Wuxue = [new CompanionSkill { Stars = 30, Name = "羽衣刀法" }] });

        Assert.That(GuideDataValidator.Validate(dataset), Has.One.Contains("羽衣刀法").And.One.Contains("30"));
    }

    [Test]
    public void 有數值卻沒有特性時會被抓出來()
    {
        var dataset = WithCompanions(夜希夷 with { Traits = [] });

        Assert.That(GuideDataValidator.Validate(dataset), Has.One.Contains("沒有特性"));
    }

    [Test]
    public void 寫明無戰鬥特性或整格空白的不算漏謄()
    {
        // 前者是原表的字面；後者是招不到的那幾位，原表那一整格都是空的
        var dataset = WithCompanions(
            夜希夷 with { Traits = [], TraitsNote = "無戰鬥特性" },
            Companion("林風眠", row: 2) with { Recruitable = false });

        Assert.That(GuideDataValidator.Validate(dataset), Is.Empty);
    }

    [Test]
    public void 推薦指到不存在的事件時會被抓出來()
    {
        var dataset = WithCompanions(夜希夷 with
        {
            Recommend = new CompanionRecommend { Quote = "夜妹子其實挺好用", Event = "a99-99" },
        });

        Assert.That(GuideDataValidator.Validate(dataset), Has.One.Contains("a99-99"));
    }

    [Test]
    public void 推薦引文改寫過時會被抓出來()
    {
        // 「挺好用」寫成「很好用」，那句「攻略推薦」就成了謄寫的人自己的評語
        var dataset = WithCompanions(夜希夷 with
        {
            Recommend = new CompanionRecommend { Quote = "夜妹子其實很好用", Event = "a01-31" },
        });

        Assert.That(GuideDataValidator.Validate(dataset), Has.One.Contains("逐字照抄"));
    }

    [Test]
    public void 推薦引文出自事件標題也算數()
    {
        var dataset = WithCompanions(Companion("南無量劍神") with
        {
            Recommend = new CompanionRecommend { Quote = "頂級打手 ×2", Event = "a14-21" },
        });

        Assert.That(GuideDataValidator.Validate(dataset), Is.Empty);
    }

    [Test]
    public void 入隊掛在沒有選項給得到的字串上時會被抓出來()
    {
        // 「入」打成「人」：這個人永遠算不出已招募，而畫面上什麼都不會說
        var dataset = WithCompanions(夜希夷 with { Joins = ["夜遊狐人隊"] });

        Assert.That(GuideDataValidator.Validate(dataset), Has.One.Contains("夜遊狐人隊").And.One.Contains("給得到"));
    }

    [Test]
    public void 入隊掛到別人身上時會被抓出來()
    {
        // 兩邊都是合法資料，別的規則都不會紅——列表只會把沒招到的童養吾標成已招募
        var dataset = WithCompanions(Companion("童養吾", joins: ["夜遊狐入隊"]));

        Assert.That(GuideDataValidator.Validate(dataset), Has.One.Contains("掛到別人身上"));
    }

    [Test]
    public void 入隊字串只寫稱號或別名也對得上()
    {
        // 夜希夷的兩個 unlock 都沒寫本名：「夜妹子」是別名，「夜遊狐入隊」是稱號。
        // 拿掉其中一樣，對應的那個就對不上了——兩條路都有在算。
        Assert.Multiple(() =>
        {
            Assert.That(
                GuideDataValidator.Validate(WithCompanions(夜希夷 with { Title = null })),
                Has.One.Contains("「夜遊狐入隊」"));
            Assert.That(
                GuideDataValidator.Validate(WithCompanions(夜希夷 with { Aliases = [] })),
                Has.One.Contains("「夜妹子」"));
        });
    }

    [Test]
    public void 圖示不存在時會被抓出來()
    {
        var root = Directory.CreateTempSubdirectory().FullName;
        try
        {
            Assert.That(
                GuideDataValidator.Validate(WithCompanions(夜希夷), root),
                Has.One.Contains("img/companions/04-3.jpg"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Test]
    public void 圖示存在時不會被誤報()
    {
        var root = Directory.CreateTempSubdirectory().FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(root, "img", "companions"));
            File.WriteAllText(Path.Combine(root, "img", "companions", "04-3.jpg"), "");

            Assert.That(GuideDataValidator.Validate(WithCompanions(夜希夷), root), Is.Empty);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Test]
    public void EnsureValid_把所有問題一次列在例外訊息裡()
    {
        var dataset = DatasetOf(
            GuideEventBuilder.An("a01-01").At(10).Requiring("看不懂"),
            GuideEventBuilder.An("a01-01").At(20));

        var ex = Assert.Throws<GuideDataException>(() => GuideDataValidator.EnsureValid(dataset));

        Assert.Multiple(() =>
        {
            Assert.That(ex.Problems, Has.Count.EqualTo(2));
            Assert.That(ex.Message, Does.Contain("看不懂").And.Contain("a01-01"));
        });
    }

    [Test]
    public void EnsureValid_資料沒問題時原樣回傳()
    {
        var dataset = DatasetOf(GuideEventBuilder.An("a01-01").At(10));

        Assert.That(GuideDataValidator.EnsureValid(dataset), Is.SameAs(dataset));
    }
}
