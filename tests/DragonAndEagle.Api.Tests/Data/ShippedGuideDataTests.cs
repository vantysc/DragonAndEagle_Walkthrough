using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using DragonAndEagle.Api.Contracts;
using DragonAndEagle.Api.Data;
using DragonAndEagle.Api.Models;
using DragonAndEagle.Api.Rules;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace DragonAndEagle.Api.Tests.Data;

/// <summary>
/// 針對真的要出貨的那份攻略資料，而不是測試捏出來的資料。
/// </summary>
/// <remarks>
/// 謄寫 22 篇原文的過程中，錯字與貼錯圖片路徑是常態。這組測試就是那道關卡：資料壞了
/// 建置就紅，不會等到有人點開網站才發現。用 <see cref="WebApplicationFactory{T}"/> 是
/// 為了讓 content root 由框架決定，測試裡不必自己往上爬目錄找專案位置。
/// </remarks>
[TestFixture]
public class ShippedGuideDataTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>任何 HTML 標記的開頭；中文與「道德&lt;5」這種比較式不會命中。</summary>
    private static readonly Regex HtmlTag = new("<[a-zA-Z/!]", RegexOptions.Compiled);

    private static readonly Regex MarkdownHeading =
        new("^#{1,6} ", RegexOptions.Multiline | RegexOptions.Compiled);

    private WebApplicationFactory<Program> _factory = null!;

    [OneTimeSetUp]
    public void SetUp() => _factory = new WebApplicationFactory<Program>()
        .WithWebHostBuilder(builder => builder.UseEnvironment(Environments.Development));

    [OneTimeTearDown]
    public void TearDown() => _factory.Dispose();

    private GuideDataset Dataset => _factory.Services.GetRequiredService<GuideDataset>();

    private IEnumerable<Article> AllArticles()
    {
        var library = _factory.Services.GetRequiredService<ArticleLibrary>();
        return library.Summaries.Select(s => library.Find(s.Number)!);
    }

    [Test]
    public void 出貨的攻略資料通過驗證_含圖片路徑()
    {
        var environment = _factory.Services.GetRequiredService<IWebHostEnvironment>();

        var problems = GuideDataValidator.Validate(Dataset, environment.WebRootPath);

        Assert.That(problems, Is.Empty, () => string.Join(Environment.NewLine, problems));
    }

    [Test]
    public void 荊襄的事件都讀進來了()
    {
        // 反過來只看地區是不準的：攻略後面會折返回三鬥坪（荊襄），那筆出自第 2 篇。
        var article01 = Dataset.Events.Where(e => e.Article == 1).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(article01, Is.Not.Empty);
            Assert.That(article01, Has.All.Matches<GuideEvent>(e => e!.Region == "荊襄"));
            Assert.That(Dataset.Events.Select(e => e.Id), Is.Unique);
        });
    }

    [Test]
    public void 第_0_到_21_篇的事件都在()
    {
        // 序章、荊襄、三主城、前期隊友、江東，加上第 6–8 篇的江南篇收尾、第 9 篇的中原開章、
        // 第 10 篇的大天王寺到隊友找回、第 11 篇的宋王府密信、西域、藏穴谷，
        // 第 12 篇的終南山密庫、夜探宋王府、丐幫崆峒衡山三處救援，
        // 第 13 篇的漠北雪原、寒玉洞、昆彌王墓，
        // 第 14 篇的少林寺、再入琅嬛閣、黑白劍神、破廟線結局，
        // 第 15 篇的全真線、東書線，第 16 篇的少林寺線、小江東線，
        // 第 17 篇的衡山線、第 18 篇的北孤線、第 19 篇的西博線、第 20 篇的金烏線，
        // 與第 21 篇的羽衣線。
        // 謄一篇就把上限往上推一格，漏掉整篇的話只有這裡看得出來——別的測試都只看單筆。
        var byArticle = Dataset.Events
            .GroupBy(e => e.Article)
            .ToDictionary(g => g.Key, g => g.Count());

        Assert.Multiple(() =>
        {
            foreach (var article in Enumerable.Range(0, 22))
            {
                Assert.That(
                    byArticle.GetValueOrDefault(article),
                    Is.GreaterThan(0),
                    $"第 {article} 篇的事件沒讀進來");
            }
        });
    }

    [Test]
    public void 每篇事件的順序不會跟別篇交錯()
    {
        // 攻略是照著走的，第 3 篇的事全部排在第 4 篇之前。謄寫時 order 打錯很容易在這裡
        // 變成兩篇交錯，玩家的待辦清單就會前後跳。
        var spans = Dataset.Events
            .GroupBy(e => e.Article)
            .Select(g => new { Article = g.Key, First = g.Min(e => e.Order), Last = g.Max(e => e.Order) })
            .OrderBy(s => s.Article)
            .ToList();

        Assert.Multiple(() =>
        {
            foreach (var (earlier, later) in spans.Zip(spans.Skip(1)))
            {
                Assert.That(
                    later.First,
                    Is.GreaterThan(earlier.Last),
                    $"第 {later.Article} 篇的 order 跟第 {earlier.Article} 篇疊到了");
            }
        });
    }

    [Test]
    public void 需要壓低道德的事件都排在低道德期結束之前()
    {
        // 整條攻略的骨幹：先壓道德掃黑店，再一路把道德衝上去，而且回不了頭。要求道德 ≤5 的
        // 事件一旦被謄寫到這個檢查點之後，玩家照著走就會發現黑店已經關了。
        //
        // 反過來的方向不成立，別加：攻略會在路過時先提「這個要道德 10，後面再回來」，
        // 所以高門檻的事件本來就會出現在低道德期中間（例如 a02-09 的李大路）。
        //
        // 例外從第 18 篇開始：「世世恨生丸」（a18-01、a18-16）讓玩家在原地把道德砍回 5 以下，
        // 道德從此不再是單向的。北孤的三本劍法與整條西博線（入門就要道德 ≤5）都建立在這件事上，
        // 所以這條檢查只管第 0–17 篇——那段期間丸子還沒備好，走過去就真的回不來。
        var pivot = Dataset.MoralityCheckpoints.Single(c => c.Id == "m03-低道德期結束");
        const int pillArticle = 18;

        var stragglers = Dataset.Events
            .Where(e => e.Order > pivot.Order
                && e.Article < pillArticle
                && RequiresMoralityAtMost(e, 5))
            .Select(e => e.Id)
            .ToList();

        Assert.That(stragglers, Is.Empty, () => $"這些事件排在提升道德之後就做不到了：{string.Join("、", stragglers)}");
    }

    private static bool RequiresMoralityAtMost(GuideEvent guideEvent, int value) =>
        guideEvent.Requires
            .Select(Requirement.Parse)
            .Any(r => r.Stat == StatNames.Morality
                && r.Operator is RequirementOperator.AtMost or RequirementOperator.LessThan
                && r.Value <= value);

    [Test]
    public void 孫姑與北孤線在資料裡是互斥的()
    {
        // 幽谷那個三選一是第一個真正的分岔：廚娘劍法跟孫姑一趟只拿得到一邊。
        var fork = Dataset.Events.Single(e => e.Id == "a05-59");
        var sunGu = fork.Choices.Single(c => c.Unlocks.Contains("孫姑入隊"));
        var beiGu = fork.Choices.Single(c => c.Unlocks.Contains("廚娘劍法"));

        Assert.Multiple(() =>
        {
            Assert.That(sunGu.Locks, Does.Contain("廚娘劍法"));
            Assert.That(beiGu.Locks, Does.Contain("孫姑入隊"));
            Assert.That(fork.Missable, Is.True);
        });
    }

    [Test]
    public void 江湖線與羽衣線的分歧真的選得出路線()
    {
        // 這個岔路本來只寫在 locks/unlocks 的自由字串裡，RouteFilter 讀的卻是 Routes，
        // 兩邊從來沒接上。route 欄位就是那條線，斷了就等於整個路線過濾又變回死的。
        var fork = Dataset.Events.Single(e => e.Id == "a01-42");

        Assert.Multiple(() =>
        {
            Assert.That(fork.Choices.Select(c => c.Route), Is.EquivalentTo(new[] { "江湖線", "羽衣線" }));
            Assert.That(Dataset.Vocabulary.Routes, Is.SupersetOf(new[] { "江湖線", "羽衣線" }));
            Assert.That(Dataset.Vocabulary.Origins, Is.Not.Empty);
        });
    }

    [Test]
    public void 選了勒索就進不去的密室_指的是真的那兩件事()
    {
        // 原本寫成 locks:["蒼雲莊密室"]——一串誰也對不上的中文字。現在指的是事件 id，
        // 哪天那兩筆改了 id 或被刪掉，驗證器就會擋下來。
        var extort = Dataset.Events
            .Single(e => e.Id == "a05-52")
            .Choices.Single(c => c.LocksEvents.Count > 0);

        Assert.That(extort.LocksEvents, Is.EquivalentTo(new[] { "a05-55", "a05-56" }));
        Assert.That(
            extort.LocksEvents.Select(id => Dataset.FindEvent(id)?.Title),
            Has.All.Contains("密"));
    }

    [Test]
    public void 藥王洞的大蟠桃_留到衡山派才用得上()
    {
        // 摘的時候什麼提示都沒有，隔了九個地點才在衡山派用得上，中途當屬性道具吃掉就沒了。
        // 這種跨事件的前置只能寫在敘述裡（沒有欄位表達得了「留著」），所以驗證器才要去
        // 檢查敘述裡的事件編號——這個測試盯的是那條線真的接著。
        var peach = Dataset.Events.Single(e => e.Id == "a06-42");
        var wife = Dataset.Events.Single(e => e.Id == "a06-51");

        Assert.Multiple(() =>
        {
            Assert.That(peach.Missable, Is.True);
            Assert.That(peach.Warning, Does.Contain(wife.Id));
            Assert.That(wife.Order, Is.GreaterThan(peach.Order));
        });
    }

    [Test]
    public void 塞北名丐與萬字符鑰匙二選一_而且道德是往下走的()
    {
        // 大雪山秘寶的門票要拿人命換，是江南篇唯一一筆倒扣的道德。時間軸上這一格是往回退的，
        // 檢查點抄成往上加的話，玩家會照著時間軸去補一點根本不該補的道德。
        var fork = Dataset.Events.Single(e => e.Id == "a07-14");
        var kill = fork.Choices.Single(c => c.Unlocks.Contains("萬字符鑰匙三"));
        var spare = fork.Choices.Single(c => c.Unlocks.Contains("塞北名丐入隊"));

        var checkpoints = Dataset.MoralityCheckpoints;
        var drops = checkpoints
            .Zip(checkpoints.Skip(1))
            .Where(pair => Target(pair.Second) < Target(pair.First))
            .Select(pair => pair.Second.Id);

        Assert.Multiple(() =>
        {
            Assert.That(kill.Locks, Does.Contain("塞北名丐入隊"));
            Assert.That(spare.Locks, Does.Contain("萬字符鑰匙三"));
            Assert.That(fork.MoralityAfter, Is.EqualTo(22));
            Assert.That(drops, Does.Contain("m07-殺塞北名丐"));
        });
    }

    private static int Target(MoralityCheckpoint checkpoint) => Requirement.Parse(checkpoint.Target).Value;

    [Test]
    public void 無名島那兩件收集品要同時壓低悟性又推高道德()
    {
        // 太玄劍與白首太玄經是同一種周目：悟性卡在 4、道德要過 20。兩個門檻方向相反，而且
        // 悟性只會愈玩愈高——其中一邊謄成反向的符號，玩家會以為隨便哪個周目順路就收得到。
        var sword = Dataset.Events.Single(e => e.Id == "a08-16");
        var scripture = Dataset.Events.Single(e => e.Id == "a08-27");

        // 道德那一頭反過來要靠時間軸推上去，所以連著檢查：檢查點沒跟上的話這本一樣拿不到
        var moralityBefore = Dataset.MoralityCheckpoints
            .Where(c => c.Order < scripture.Order)
            .Max(Target);

        Assert.Multiple(() =>
        {
            Assert.That(Requirements(sword), Does.Contain("悟性≤4"));
            Assert.That(Requirements(scripture), Does.Contain("悟性≤4"));
            Assert.That(Requirements(scripture), Does.Contain("道德≥21"));
            Assert.That(sword.Missable, Is.True);
            Assert.That(scripture.Missable, Is.True);
            Assert.That(moralityBefore, Is.GreaterThanOrEqualTo(21), "道德還沒推到 21，白首太玄經是拿不到的");
        });
    }

    /// <summary>條件字串正規化過再比對，免得被全形半形或 &gt;= 與 ≥ 的寫法差異絆倒。</summary>
    private static IEnumerable<string> Requirements(GuideEvent guideEvent)
        => guideEvent.Requires.Select(r => Requirement.Parse(r).ToString());

    [Test]
    public void 金烏線是選得出來的_不是只寫在敘述裡()
    {
        // 中原開章的三選一。ValidateRouteOrder 找不到分歧時是直接放行的，所以「路線名進了
        // vocabulary」跟「真的有選項選得到它」是兩件事——只做前者，整條路線檢查等於沒開。
        var fork = Dataset.Events.Single(e => e.Id == "a09-06");

        Assert.Multiple(() =>
        {
            Assert.That(fork.Choices.Select(c => c.Route), Does.Contain("金烏線"));
            Assert.That(Dataset.Vocabulary.Routes, Does.Contain("金烏線"));
            Assert.That(fork.Missable, Is.True);

            // 分歧本身也是道德 +1 的那一格，時間軸得跟得上
            Assert.That(fork.MoralityAfter, Is.EqualTo(26));
        });
    }

    [Test]
    public void 北上中原會關掉的那幾件事_全都排在觸發點之前()
    {
        // 找神匠一觸發，野擂臺就沒了、全不靈也走了。這筆的價值全在「先回頭做完」，
        // 而那句話只有在被鎖的事件真的排在前面時才成立——列到後面去就變成叫玩家回到未來。
        var trigger = Dataset.Events.Single(e => e.Id == "a09-01");
        var closed = trigger.Choices.SelectMany(c => c.LocksEvents).ToList();

        Assert.That(closed, Is.Not.Empty, "沒列出任何會被關掉的事件，那這個警告等於沒寫");
        Assert.Multiple(() =>
        {
            foreach (var id in closed)
            {
                var lost = Dataset.Events.Single(e => e.Id == id);
                Assert.That(lost.Order, Is.LessThan(trigger.Order), $"{id} 排在觸發點之後，回不去了");
            }
        });
    }

    [Test]
    public void 小相國寺三選一是真的三選一_每個選項都鎖掉另外兩個的收穫()
    {
        // 驗證器只確認「locks 寫的東西有某個選項給得到」，對不對稱它一無所知。三個選項裡
        // 少寫一組 locks，站上就會說救了鬼面書生還拿得到晚煙飛素練——可那三個人只活得了一個。
        var fork = Dataset.Events.Single(e => e.Id == "a10-17");
        var everything = fork.Choices.SelectMany(c => c.Unlocks).ToHashSet();

        Assert.That(fork.Choices, Has.Count.EqualTo(3));
        Assert.Multiple(() =>
        {
            foreach (var choice in fork.Choices)
            {
                Assert.That(
                    choice.Unlocks.Concat(choice.Locks),
                    Is.EquivalentTo(everything),
                    $"「{choice.Text}」沒把另外兩個選項的收穫都算進來");
            }
        });
    }

    [Test]
    public void 隊友找回那一段全部標成錯過就沒了()
    {
        // 第 10 篇後半是散在五個地區的一次性事件：包狗兒不選救下當場就死，大黃狗入幫之後
        // 就不見了。這一段漏標 missable 的那筆會沉到待辦底下，等玩家想起來早就過期了。
        var reunion = Dataset.Events
            .Where(e => e.Article == 10 && e.Order >= 5300)
            .Where(e => e.Kind is EventKind.取得 or EventKind.決策)
            .ToList();

        Assert.That(reunion, Has.Count.GreaterThanOrEqualTo(8), "隊友找回那一段沒謄進來");
        Assert.That(reunion, Has.All.Matches<GuideEvent>(e => e!.Missable));
    }

    [Test]
    public void 每一個入幫的路口都接上了大黃狗的期限()
    {
        // a10-36 的警告是「一定要趕在加入幫派之前做完」，而入幫的機會散在後面好幾篇。
        // 期限只寫在 note 裡等於要玩家自己記——第 11 篇每個入得了幫的選項都要把 a10-36
        // 鎖起來，玩家勾了那個選項才看得到大黃狗已經沒了。
        var joins = Dataset.Events
            .Where(e => e.Article == 11)
            .SelectMany(e => e.Choices)
            .Where(c => c.LocksEvents.Contains("a10-36"))
            .ToList();

        Assert.That(joins, Has.Count.EqualTo(2), "第 11 篇有兩個選項會當場入幫：自己當幫主與直接加入");
        Assert.That(
            joins,
            Has.All.Matches<GuideChoice>(c => c!.Locks.Contains("大黃狗歸隊")),
            "鎖掉 a10-36 卻沒說大黃狗拿不到，玩家在收穫那一欄就看不到損失");
    }

    [Test]
    public void 華山六個蒲團都靠武理門檻自己浮回待辦()
    {
        // 「武理滿 300 再回來」正是使用者說記不住的那一類。RequirementOutcome 是 AND 起來的，
        // 所以五個蒲團一定要拆成五筆各帶一個門檻——寫成一筆五個 requires 就變成要五項全滿。
        var cushions = Dataset.Events
            .Where(e => e.Article == 11 && e.Location == "華山" && e.Requires.Count > 0)
            .ToList();

        Assert.That(cushions, Has.Count.EqualTo(5));
        Assert.Multiple(() =>
        {
            foreach (var cushion in cushions)
            {
                Assert.That(cushion.Requires, Has.Count.EqualTo(1), $"{cushion.Id} 把兩個門檻併在一起了");
                Assert.That(Requirement.Parse(cushion.Requires[0]).Value, Is.EqualTo(300));
                Assert.That(cushion.Missable, Is.False, $"{cushion.Id} 標成 missable 就會一直卡在待辦最前面");
            }
        });
    }

    [Test]
    public void 第_11_篇的道德加到三十一()
    {
        // 第 11 篇是連續五個 +1，中間任何一個漏標，後面篇章的道德門檻就全部對不上。
        var risers = Dataset.Events
            .Where(e => e.Article == 11)
            .Where(e => e.MoralityAfter is not null)
            .OrderBy(e => e.Order)
            .ToList();

        Assert.That(risers.Select(e => e.MoralityAfter), Is.EqualTo(new int?[] { 27, 28, 29, 30, 31 }));
        Assert.That(
            risers,
            Has.All.Matches<GuideEvent>(e => e!.Missable),
            "道德窗口過了就沒了，每一筆都要標 missable");
    }

    [Test]
    public void 丐幫當幫主那條把三個隊友一起關掉()
    {
        // 自己當丐幫幫主等於入幫，代價是小啞巴、崆峒師徒、大黃狗一次全沒。
        // 這三筆散在三篇裡，只有從選項這一頭看才看得出是同一個代價。
        var chief = Dataset.Events.Single(e => e.Id == "a12-15").Choices
            .Single(c => c.Text.Contains("當上丐幫幫主"));

        Assert.Multiple(() =>
        {
            Assert.That(chief.LocksEvents, Does.Contain("a12-18"), "小啞巴收不到");
            Assert.That(chief.LocksEvents, Does.Contain("a12-26"), "崆峒師徒邀不到");
            Assert.That(chief.LocksEvents, Does.Contain("a10-36"), "大黃狗歸不了隊");
        });
    }

    [Test]
    public void 每一個入幫的路口都指回崆峒師徒()
    {
        // 「已經有門派就邀不到」是反向條件，requires 表達不了，只能從入幫那一頭用 locksEvents 指回來。
        // 第 11 篇兩個小江東路口、第 12 篇丐幫幫主與衡山拜入、第 13 篇全真派、第 14 篇少林寺，
        // 加上第 15 篇正式拜師的全真與東書、第 16 篇的少林與小江東、第 17 篇的衡山、
        // 第 18 篇的北孤、第 19 篇的西博。一個都不能漏。
        var joins = Dataset.Events
            .SelectMany(e => e.Choices)
            .Where(c => c.LocksEvents.Contains("a10-36"))
            .ToList();

        Assert.That(
            joins,
            Has.Count.EqualTo(13),
            "入幫的路口：小江東當幫主、直接入小江東、丐幫當幫主、拜入衡山派、"
                + "第 13 篇加入全真派、入少林寺，加上第 15 篇正式拜師的全真與東書、"
                + "第 16 篇的拜入少林與加入小江東、第 17 篇的拜入衡山派、第 18 篇的拜師北孤、"
                + "第 19 篇的拜師西博");
        Assert.That(
            joins.Where(c => c.LocksEvents.Contains("a12-26")).ToList(),
            Has.Count.EqualTo(3),
            "第 12 篇崆峒之前的入幫路口都要指回 a12-26；衡山派與全真派排在崆峒之後，不算");
    }

    [Test]
    public void 第_12_篇的道德加到三十四()
    {
        var risers = Dataset.Events
            .Where(e => e.Article == 12 && e.MoralityAfter is not null)
            .OrderBy(e => e.Order)
            .ToList();

        Assert.Multiple(() =>
        {
            Assert.That(risers.Select(e => e.MoralityAfter), Is.EqualTo(new int?[] { 32, 33, 34 }));
            Assert.That(risers, Has.All.Matches<GuideEvent>(e => e!.Missable), "推道德的選擇都是錯過就沒了");
        });
    }

    [Test]
    public void 血池那條線的東西全部標成低道德()
    {
        // 第 13 篇最好的收穫全部鎖在道德 0 以下，而這條攻略一路推高道德。
        // 這些不會進待辦（不能把玩家永遠拿不到的門檻掛在那裡），所以只能從配裝表這一頭確認沒漏標。
        var bloodPool = Dataset.Loadout.Where(i => i.FromEvent is "a13-45" or "a13-46" or "a13-47").ToList();

        Assert.That(bloodPool, Has.Count.EqualTo(7), "霹靂狂刀、天山神芒，加上血池的一個特性與四本蒲團武學");
        Assert.That(
            bloodPool.Where(i => i.FromEvent == "a13-47").ToList(),
            Has.All.Matches<LoadoutItem>(i => i!.Requires.Any(r => Requirement.Parse(r).Stat == StatNames.Morality)),
            "血池那五件都要標出道德門檻，不然玩家會以為順路就拿得到");
    }

    [Test]
    public void 老王死了整條漠北線就沒了()
    {
        // 小商橋選冷漠不只是道德 −1，老王是真的會死；
        // 漠北雪原、寒玉洞、終南山全真派都掛在他身上，所以這一筆必須是 missable 加 warning。
        var xiaoshangqiao = Dataset.Events.Single(e => e.Id == "a13-01");

        Assert.Multiple(() =>
        {
            Assert.That(xiaoshangqiao.Missable, Is.True);
            Assert.That(xiaoshangqiao.Warning, Is.Not.Null.And.Contains("老王"));
            Assert.That(xiaoshangqiao.Choices.Where(c => c.Recommended).ToList(), Has.Count.EqualTo(1));
        });
    }

    [Test]
    public void 第_13_篇的道德只加一次()
    {
        var risers = Dataset.Events
            .Where(e => e.Article == 13 && e.MoralityAfter is not null)
            .OrderBy(e => e.Order)
            .ToList();

        Assert.That(risers.Select(e => e.MoralityAfter), Is.EqualTo(new int?[] { 35 }));
    }

    [Test]
    public void 字彙表裡的十一條路線一條都不少()
    {
        // GuideVocabulary 一開始就預告了十一條。少一條的話，謄到那一篇時 routes 一填就
        // 過不了驗證，而錯誤訊息只會說「路線名不在字彙表裡」，不會提醒你是整批漏掉。
        string[] expected =
        [
            "江湖線", "羽衣線", "金烏線", "破廟線", "全真線", "東書線",
            "少林寺線", "小江東線", "衡山線", "北孤線", "西博線",
        ];

        Assert.That(Dataset.Vocabulary.Routes, Is.EquivalentTo(expected));
    }

    [Test]
    public void 第_15_篇除了共通的幾筆之外都標了路線()
    {
        // 第 15 篇起是互斥路線。漏填 routes 的那一筆會對所有路線都顯示，
        // 把兩百多件不相干的事灌進別人的待辦——這是這一階段最容易犯的錯。
        var unrouted = Dataset.Events
            .Where(e => e.Article == 15 && e.Routes.Count == 0)
            .Select(e => e.Id)
            .ToList();

        Assert.That(
            unrouted,
            Is.EquivalentTo(new[] { "a15-01", "a15-02", "a15-03", "a15-24", "a15-25" }),
            "不分路線的只有：南婆那題的修正、拜師前的準備、兩個分歧點本身"
                + "（還沒選就看得到才叫分歧），以及「沒拜東書才回收得了上官楠」");
    }

    [Test]
    public void 全真與東書的事件各自只屬於自己那條線()
    {
        var article15 = Dataset.Events.Where(e => e.Article == 15).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(
                article15.Where(e => e.Routes.Contains("全真線")).ToList(),
                Has.Count.EqualTo(20),
                "全真線從入門三書到退門共 20 件（分歧點 a15-03 本身不算）");
            Assert.That(
                article15.Where(e => e.Routes.Contains("東書線")).ToList(),
                Has.Count.EqualTo(17),
                "東書線從入門三書到退門共 17 件（分歧點 a15-24 本身不算）");
            Assert.That(
                article15,
                Has.None.Matches<GuideEvent>(e => e!.Routes.Count > 1),
                "第 15 篇的兩條線互斥，沒有一筆同時屬於兩條");
        });
    }

    [Test]
    public void 第_16_篇除了共通的幾筆之外都標了路線()
    {
        var unrouted = Dataset.Events
            .Where(e => e.Article == 16 && e.Routes.Count == 0)
            .Select(e => e.Id)
            .ToList();

        Assert.That(
            unrouted,
            Is.EquivalentTo(new[] { "a16-01", "a16-02", "a16-03", "a16-04", "a16-32" }),
            "不分路線的只有：入少林之前限定的那兩件、偷卷軸與踢館，以及兩個分歧點本身");
    }

    [Test]
    public void 少林與小江東的事件各自只屬於自己那條線()
    {
        var article16 = Dataset.Events.Where(e => e.Article == 16).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(
                article16.Where(e => e.Routes.Contains("少林寺線")).ToList(),
                Has.Count.EqualTo(27),
                "少林寺線從入門三書到退門共 27 件（分歧點 a16-04 本身不算）");
            Assert.That(
                article16.Where(e => e.Routes.Contains("小江東線")).ToList(),
                Has.Count.EqualTo(19),
                "小江東線從當幫主到退門共 19 件（分歧點 a16-32 本身不算）");
            Assert.That(
                article16,
                Has.None.Matches<GuideEvent>(e => e!.Routes.Count > 1),
                "第 16 篇的兩條線互斥，沒有一筆同時屬於兩條");
        });
    }

    [Test]
    public void 入少林之前限定的那兩件都標了_missable()
    {
        // 16.md:42-43 特別點名的兩件：入門之後虛通會擋住塔上那本經，
        // 空空的酒藝對話則會被門派對話覆蓋。錯過就是這一輪沒有了。
        var beforeJoining = Dataset.Events
            .Where(e => e.Id is "a16-01" or "a16-02")
            .ToList();

        Assert.Multiple(() =>
        {
            Assert.That(beforeJoining, Has.Count.EqualTo(2));
            Assert.That(beforeJoining, Has.All.Matches<GuideEvent>(e => e!.Missable));
            Assert.That(
                beforeJoining,
                Has.All.Matches<GuideEvent>(e => e!.Order < 7590),
                "兩件都要排在拜入少林（a16-04）之前，玩家才來得及做");
        });
    }

    [Test]
    public void 加入小江東才收得回鬼手與宮商羽()
    {
        // 第 4、7、10、11 篇一路鋪的伏筆全落在這一步：離隊的那兩位只有小江東線收得回來。
        var join = Dataset.Events.Single(e => e.Id == "a16-32").Choices.Single();

        Assert.Multiple(() =>
        {
            Assert.That(join.Route, Is.EqualTo("小江東線"));
            Assert.That(join.Unlocks, Is.EquivalentTo(new[] { "鬼手歸隊", "宮商羽歸隊" }));
            Assert.That(join.LocksEvents, Does.Contain("a10-36"), "入幫就收不到大黃狗");
        });
    }

    [Test]
    public void 第_17_篇除了拜師之前的幾筆之外都標了路線()
    {
        var unrouted = Dataset.Events
            .Where(e => e.Article == 17 && e.Routes.Count == 0)
            .Select(e => e.Id)
            .ToList();

        Assert.That(
            unrouted,
            Is.EquivalentTo(new[] { "a17-01", "a17-02", "a17-03", "a17-04" }),
            "不分路線的只有：踢館這條替代路、進門的劇情與掌門劍，以及分歧點本身");
    }

    [Test]
    public void 太玄經的儒門解法東書與衡山兩條線都看得到()
    {
        // 17.md:38 說的是無名島那本的正規替代路：入了儒門才拿得到「更怪的怪圖」。
        // 它是全站唯一一筆同時屬於兩條線的事件，所以特別釘一條——別的地方寫成這樣都是漏標。
        var taixuan = Dataset.Events.Single(e => e.Id == "a17-12");
        var multi = Dataset.Events.Where(e => e.Routes.Count > 1).Select(e => e.Id).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(taixuan.Routes, Is.EquivalentTo(new[] { "東書線", "衡山線" }));
            Assert.That(multi, Is.EquivalentTo(new[] { "a17-12" }));
        });
    }

    [Test]
    public void 衡山線報名之後還有炎婆那段支線()
    {
        // 別條線報名武林會就直接結束了，衡山線不是——順序寫反的話玩家會錯過第二本十星。
        var signUp = Dataset.Events.Single(e => e.Id == "a17-23");
        var yanpo = Dataset.Events.Single(e => e.Id == "a17-24");
        var ending = Dataset.Events.Single(e => e.Id == "a17-25");

        Assert.Multiple(() =>
        {
            Assert.That(signUp.Order, Is.LessThan(yanpo.Order));
            Assert.That(yanpo.Order, Is.LessThan(ending.Order));
            Assert.That(
                new[] { signUp, yanpo, ending },
                Has.All.Matches<GuideEvent>(e => e!.Missable),
                "三筆都是錯過就沒了");
        });
    }

    [Test]
    public void 第_18_篇除了拜師之前的幾筆之外都標了路線()
    {
        var unrouted = Dataset.Events
            .Where(e => e.Article == 18 && e.Routes.Count == 0)
            .Select(e => e.Id)
            .ToList();

        Assert.That(
            unrouted,
            Is.EquivalentTo(new[]
            {
                "a18-01", "a18-02", "a18-03", "a18-04",
                "a18-05", "a18-06", "a18-07", "a18-08",
            }),
            "不分路線的是備丸子、廚娘劍法的前置、拜師之前的劇情、踢館那條替代路，以及分歧點本身");
    }

    [Test]
    public void 北孤的三本劍法照道德由高到低排()
    {
        // 北孤只判定當下的道德，所以三本要在同一次拜訪裡由高往低嗑丸子拿。順序寫反就少拿兩本。
        var high = Dataset.Events.Single(e => e.Id == "a18-13");
        var mid = Dataset.Events.Single(e => e.Id == "a18-14");
        var low = Dataset.Events.Single(e => e.Id == "a18-15");

        Assert.Multiple(() =>
        {
            Assert.That(high.Requires, Is.EquivalentTo(new[] { "道德≥26" }));
            Assert.That(mid.Requires, Is.EquivalentTo(new[] { "道德≤23" }));
            Assert.That(low.Requires, Is.EquivalentTo(new[] { "道德≤4" }));
            Assert.That(high.Order, Is.LessThan(mid.Order));
            Assert.That(mid.Order, Is.LessThan(low.Order));
        });
    }

    [Test]
    public void 廚娘劍法是北孤線的硬前置()
    {
        // 05.md 那題選了憐憫（現在的推薦路）就拿不到廚娘劍法，第 18 篇整條後續也就沒了。
        // 這是跨十三篇的因果，最容易謄丟。
        var sunGu = Dataset.Events.Single(e => e.Id == "a05-59");
        var prerequisite = Dataset.Events.Single(e => e.Id == "a18-02");

        Assert.Multiple(() =>
        {
            Assert.That(
                sunGu.Choices.Any(c => c.Unlocks.Contains("廚娘劍法")),
                Is.True,
                "廚娘劍法只從這一題出來");
            Assert.That(prerequisite.Missable, Is.True);
        });
    }

    [Test]
    public void 第_19_篇除了拜師之前的幾筆之外都標了路線()
    {
        var unrouted = Dataset.Events
            .Where(e => e.Article == 19 && e.Routes.Count == 0)
            .Select(e => e.Id)
            .ToList();

        Assert.That(
            unrouted,
            Is.EquivalentTo(new[]
            {
                "a19-01", "a19-02", "a19-03", "a19-04", "a19-05", "a19-06",
            }),
            "不分路線的是壓道德、邪門根基、八封信前置、密室石獅子、門口偷東西，以及分歧點本身");
    }

    [Test]
    public void 西博線的入門條件在分歧之前就講清楚了()
    {
        // 這條線是邪線專用：道德一旦沒壓下來，走到門口才發現進不去就太晚了。
        // 所以「道德 ≤5」跟【邪門根基】兩件事都必須排在拜師那一筆之前。
        var morality = Dataset.Events.Single(e => e.Id == "a19-01");
        var root = Dataset.Events.Single(e => e.Id == "a19-02");
        var join = Dataset.Events.Single(e => e.Id == "a19-06");

        Assert.Multiple(() =>
        {
            Assert.That(morality.Requires, Is.EquivalentTo(new[] { "道德≤5" }));
            Assert.That(morality.Order, Is.LessThan(join.Order));
            Assert.That(root.Order, Is.LessThan(join.Order));
            Assert.That(
                join.Choices.Single().Route,
                Is.EqualTo("西博線"));
        });
    }

    [Test]
    public void 西廟結局的兩個選項對得起來()
    {
        // 第 19 篇最後那一問是唯一結算畫面不同的結局的入口。感化那條給、取代那條鎖，
        // 兩邊要對得上，否則驗證器只看得出「locks 找不到對應的 unlocks」而看不出方向反了。
        var finale = Dataset.Events.Single(e => e.Id == "a19-24");
        var mercy = finale.Choices.Single(c => c.Unlocks.Contains("西廟結局"));
        var duel = finale.Choices.Single(c => c.Locks.Contains("西廟結局"));

        Assert.Multiple(() =>
        {
            Assert.That(mercy.Recommended, Is.True, "感化才走得到西廟");
            Assert.That(duel.Recommended, Is.False);
            Assert.That(finale.Missable, Is.True);
        });
    }

    [Test]
    public void 第_20_篇整篇都是金烏線()
    {
        // 金烏線的分岔不在這一篇，而在第 9 篇（a09-06 選 3），所以第 20 篇沒有「分歧之前」
        // 那幾筆——每一件事都已經在線上了。漏填 routes 的話會灌進所有人的待辦。
        var offRoute = Dataset.Events
            .Where(e => e.Article == 20 && !e.Routes.SequenceEqual(new[] { "金烏線" }))
            .Select(e => e.Id)
            .ToList();

        Assert.That(offRoute, Is.Empty, () => $"這幾筆沒標成金烏線專屬：{string.Join("、", offRoute)}");
    }

    [Test]
    public void 走金烏線就進不了小江東與衡山()
    {
        // 20.md:278 與 20.md:500 的兩條反向限制。requires 表達不了「已經站隊了就做不到」，
        // 只能從分岔那一頭用 locksEvents 指過去——而分岔遠在第 9 篇，最容易忘。
        var fork = Dataset.Events.Single(e => e.Id == "a09-06");
        var goldenCrow = fork.Choices.Single(c => c.Route == "金烏線");

        Assert.That(
            goldenCrow.LocksEvents,
            Is.EquivalentTo(new[] { "a16-32", "a17-04" }),
            "a16-32 是加入小江東，a17-04 是拜入衡山派");
    }

    [Test]
    public void 第_21_篇整篇都是羽衣線()
    {
        // 跟第 20 篇同理：分岔早在第 1 篇的江夏渡口（a01-42），這一篇沒有「分歧之前」。
        var offRoute = Dataset.Events
            .Where(e => e.Article == 21 && !e.Routes.SequenceEqual(new[] { "羽衣線" }))
            .Select(e => e.Id)
            .ToList();

        Assert.That(offRoute, Is.Empty, () => $"這幾筆沒標成羽衣線專屬：{string.Join("、", offRoute)}");
    }

    [Test]
    public void 羽衣線從頭到尾入不了任何門派()
    {
        // 21.md:112。羽衣線是唯一一條沒有拜師路口的線，而代價要在第 1 篇選線的當下就講明白，
        // 不是走到第 15 篇才發現七個門派全部關著。
        var ferry = Dataset.Events.Single(e => e.Id == "a01-42");
        var feather = ferry.Choices.Single(c => c.Route == "羽衣線");

        var joins = Dataset.Events
            .Where(e => e.Article == 21)
            .SelectMany(e => e.Choices)
            .Where(c => c.LocksEvents.Contains("a10-36"))
            .ToList();

        Assert.Multiple(() =>
        {
            Assert.That(
                feather.LocksEvents,
                Is.EquivalentTo(new[] { "a15-03", "a15-24", "a16-04", "a16-32", "a17-04", "a18-08", "a19-06" }),
                "第 15–19 篇那七個拜師／入幫的路口，走羽衣線一個都到不了");
            Assert.That(joins, Is.Empty, "羽衣線自己也不該冒出新的入門路口");
        });
    }

    [Test]
    public void 火摺子沒買到金烏線就少一本藥王悟真篇()
    {
        // 限時商店買的一件五塊錢的雜物，卡著後面 130 醫術那條線。兩筆都要是 missable，
        // 而且買的那筆一定要排在用的那筆前面。
        var flint = Dataset.Events.Single(e => e.Id == "a20-03");
        var book = Dataset.Events.Single(e => e.Id == "a20-05");
        var palm = Dataset.Events.Single(e => e.Id == "a20-15");

        Assert.Multiple(() =>
        {
            Assert.That(flint.Missable, Is.True);
            Assert.That(book.Missable, Is.True);
            Assert.That(flint.Order, Is.LessThan(book.Order));
            Assert.That(book.Order, Is.LessThan(palm.Order));
            Assert.That(palm.Requires, Is.EquivalentTo(new[] { "醫術≥130" }));
        });
    }

    [Test]
    public void 南婆那題的修正兩個選項對得起來()
    {
        // 15.md 開頭回頭改了第 11 篇的這一題：要選冷漠木妹子才會告白。
        // 這種跨篇的修正最容易謄丟，所以釘一條。
        var nanpo = Dataset.Events.Single(e => e.Id == "a11-37");

        Assert.Multiple(() =>
        {
            Assert.That(nanpo.Missable, Is.True);
            Assert.That(
                nanpo.Choices.Single(c => c.Unlocks.Contains("木晚風告白")).Recommended,
                Is.False,
                "告白那條要放棄道德 +1，全站的道德時間軸是照選俠義推的");
            Assert.That(
                nanpo.Choices.Single(c => c.Recommended).Locks,
                Does.Contain("木晚風告白"));
        });
    }

    [Test]
    public void 破廟線的分歧點在第_14_篇而且只有一個()
    {
        // ValidateRouteOrder 靠這個分歧點判斷「路線專屬事件有沒有排在分歧前面」。
        // 沒有任何選項填 route 的話那條檢查會靜靜放行，等於白做——所以這裡直接把它釘死。
        var branches = Dataset.Events
            .SelectMany(e => e.Choices.Select(c => (Event: e, Choice: c)))
            .Where(x => x.Choice.Route == "破廟線")
            .ToList();

        Assert.That(branches, Has.Count.EqualTo(1), "破廟線只從 a14-25 進師兄房間那一個選項分出去");
        Assert.Multiple(() =>
        {
            Assert.That(branches[0].Event.Id, Is.EqualTo("a14-25"));
            Assert.That(
                Dataset.Events.Where(e => e.Routes.Contains("破廟線")).ToList(),
                Has.All.Matches<GuideEvent>(e => e!.Order > branches[0].Event.Order),
                "破廟線專屬的事件都要排在分歧之後");
        });
    }

    [Test]
    public void 個人線結局卡在隊友等級八十()
    {
        // 自由字串的屬性名，Requirement 照樣解析得了；前端欄位也是從資料反推的，不必改程式。
        var personal = Dataset.Events.Single(e => e.Id == "a14-26");
        var level = personal.Requires.Select(Requirement.Parse).Single();

        Assert.Multiple(() =>
        {
            Assert.That(level.Stat, Is.EqualTo("等級"));
            Assert.That(level.Operator, Is.EqualTo(RequirementOperator.AtLeast));
            Assert.That(level.Value, Is.EqualTo(80));
            Assert.That(personal.Missable, Is.True);
        });
    }

    [Test]
    public void 上官楠的歸隊路徑掛在羽衣三俠那個三選一上()
    {
        // 14.md:215 直接回頭咬 a10-17：救了鬼面書生，上官楠與阿狐就只剩東書線可走。
        var rescue = Dataset.Events.Single(e => e.Id == "a10-17");
        var scholar = rescue.Choices.Single(c => c.Text == "救鬼面書生");

        Assert.Multiple(() =>
        {
            Assert.That(scholar.Locks, Does.Contain("上官楠白鹿洞歸隊"));
            Assert.That(
                rescue.Choices.Where(c => c.Unlocks.Contains("上官楠白鹿洞歸隊")).ToList(),
                Has.Count.EqualTo(2),
                "救夜妹子與救童老大這兩條才走得到白鹿洞書院");
        });
    }

    [Test]
    public void 少林寺踢館與琅嬛閣藥人都標成錯過型()
    {
        // 踢完少林寺就再也進不來，藥人身上那本偷不到就沒有第二次。
        var oneWay = new[] { "a14-10", "a14-15", "a14-20", "a14-21" }
            .Select(id => Dataset.Events.Single(e => e.Id == id))
            .ToList();

        Assert.That(oneWay, Has.All.Matches<GuideEvent>(e => e!.Missable));
        Assert.That(
            Dataset.Events.Single(e => e.Id == "a14-10").Warning,
            Does.Contain("再也進不來"));
    }

    [Test]
    public void 第_14_篇的道德只加一次()
    {
        // 野狐嶺跟野狐翁對話選俠義，35 推到 36。這一篇就這麼一個 +1。
        var marks = Dataset.Events
            .Where(e => e.Article == 14 && e.MoralityAfter is not null)
            .OrderBy(e => e.Order)
            .Select(e => e.MoralityAfter)
            .ToArray();

        Assert.That(marks, Is.EqualTo(new int?[] { 36 }));
    }

    [Test]
    public void 建角色的決策排在所有地區事件之前()
    {
        // 出身與初始特性選完才會進破廟，順序不能亂
        var firstRegionEvent = Dataset.InOrder.First(e => e.Article > 0);
        var creation = Dataset.Events.Where(e => e.Article == 0);

        Assert.That(
            creation,
            Has.All.Matches<GuideEvent>(e => e!.Order < firstRegionEvent.Order));
    }

    [Test]
    public void 收鬼手被標成錯過型事件且要求道德不大於五()
    {
        // 整個襄樊最不能失手的一關：錯過就再也偷不到新手地圖那幾樣東西
        var guishou = Dataset.Events.Single(e => e.Id == "a01-30");

        Assert.Multiple(() =>
        {
            Assert.That(guishou.Missable, Is.True);
            Assert.That(guishou.Requires, Does.Contain("道德≤5"));
            Assert.That(guishou.Choices.Count(c => c.Recommended), Is.EqualTo(1));
        });
    }

    [Test]
    public void 道德檢查點照順序排且都在講道德()
    {
        var checkpoints = Dataset.MoralityCheckpoints;

        Assert.Multiple(() =>
        {
            Assert.That(checkpoints, Is.Not.Empty);
            Assert.That(
                checkpoints.Select(c => Requirement.Parse(c.Target).Stat),
                Has.All.EqualTo(StatNames.Morality));

            // 時間軸是照這個順序畫的，檢查點插錯位置就會指錯下一步
            Assert.That(checkpoints.Select(c => c.Order), Is.Ordered);
        });
    }

    [Test]
    public async Task 事件_api_回傳依順序排好的清單()
    {
        var client = _factory.CreateClient();

        var events = await client.GetFromJsonAsync<List<GuideEvent>>("/api/events", Json);

        Assert.That(events, Is.Not.Null.And.Not.Empty);
        Assert.That(events!.Select(e => e.Order), Is.Ordered);
    }

    [Test]
    public async Task 查不到的事件_回傳_404()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/api/events/沒這個事件");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task 二十二篇繁體原文都送得出來()
    {
        var client = _factory.CreateClient();

        var articles = await client.GetFromJsonAsync<List<ArticleSummary>>("/api/articles", Json);

        Assert.That(articles, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(articles!.Select(a => a.Number), Is.EqualTo(Enumerable.Range(0, 22)));
            Assert.That(articles, Has.All.Matches<ArticleSummary>(a => !string.IsNullOrWhiteSpace(a!.Title)));
        });
    }

    [Test]
    public async Task 單篇原文_含正文與來源連結()
    {
        var client = _factory.CreateClient();

        var article = await client.GetFromJsonAsync<Article>("/api/articles/1", Json);

        Assert.That(article, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(article!.Body, Is.Not.Empty);
            Assert.That(article.Body, Does.Not.StartWith("---"), "正文不該還帶著 frontmatter");
            Assert.That(article.Body, Does.Contain("img/01/"));
            Assert.That(article.SourceUrl, Does.StartWith("https://"));
        });
    }

    [Test]
    public void 原文正文是純_markdown_沒有夾帶_html()
    {
        // 前端拿 v-html 把正文直接渲染出去，中間沒有再過一層淨化。前提是原文只有純文字，
        // 這個測試就是那個前提：哪天重抓夾進 <script>，先在這裡紅，而不是在使用者的瀏覽器裡。
        var offenders = AllArticles()
            .Where(a => HtmlTag.IsMatch(a.Body))
            .Select(a => a.Number)
            .ToList();

        Assert.That(offenders, Is.Empty, () => $"第 {string.Join("、", offenders)} 篇夾了 HTML");
    }

    [Test]
    public void 原文正文沒有自己的_markdown_標題()
    {
        // 前端把「~襄陽城」換成 h2，再照出現順序配錨點 id。原文自己冒出標題會把順序錯開，
        // 地點跳轉就會跳到別的段落去。
        var offenders = AllArticles()
            .Where(a => MarkdownHeading.IsMatch(a.Body))
            .Select(a => a.Number)
            .ToList();

        Assert.That(offenders, Is.Empty, () => $"第 {string.Join("、", offenders)} 篇有 markdown 標題");
    }

    [Test]
    public async Task 打錯的_api_路徑_回傳_404_而不是首頁()
    {
        // SPA 的 fallback 會把認不得的路徑換成 index.html，/api 底下不該落進去
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/api/沒這個東西");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task 沒有這篇原文_回傳_404()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/api/articles/99");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task 事件引用的圖片_真的取得到()
    {
        // 驗證器只確認檔案在硬碟上；這裡確認它也真的從 wwwroot 送得出去
        var client = _factory.CreateClient();
        var image = Dataset.Events.SelectMany(e => e.Images).First();

        var response = await client.GetAsync($"/{image}");

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(response.Content.Headers.ContentType?.MediaType, Is.EqualTo("image/jpeg"));
        });
    }

    [Test]
    public async Task 送出玩家進度_算出待辦與道德建議()
    {
        var client = _factory.CreateClient();
        var request = new PlayerStateRequest
        {
            Playthrough = 1,
            Stats = { ["道德"] = 8 },
            CompletedEventIds = { "a01-01", "a01-02" },
        };

        var response = await client.PostAsJsonAsync("/api/plan", request, Json);
        var plan = await response.Content.ReadFromJsonAsync<PlanResponse>(Json);

        Assert.That(plan, Is.Not.Null);
        Assert.Multiple(() =>
        {
            // 位置取已完成事件中順序最大的那個
            Assert.That(plan!.Position.Order, Is.EqualTo(20));
            Assert.That(plan.Upcoming.Select(p => p.EventId), Does.Not.Contain("a01-01"));

            // 道德 8 高於襄陽進城後該有的 5，時間軸要說得出差多少
            var checkpoint = plan.Morality.Checkpoints.First(c => c.Checkpoint.Id == "m01-襄陽進城");
            Assert.That(checkpoint.Direction, Is.EqualTo(MoralityDirection.NeedsLower));
            Assert.That(checkpoint.Gap, Is.EqualTo(3));
        });
    }

    [Test]
    public async Task 計畫的_JSON_欄位名稱跟前端手抄的那份型別對得上()
    {
        // 前端 api/plan.ts 是照著 C# 手抄的，沒有 codegen。上面那幾個測試都是反序列化
        // 回 C# 型別，所以就算欄位名或大小寫變了也照樣綠——真正在線上壞掉的是瀏覽器。
        // 這裡直接看原始 JSON：改欄位名、把 IsMet 標成 JsonIgnore、拔掉字串列舉，都要在這裡紅。
        var client = _factory.CreateClient();
        var request = new PlayerStateRequest
        {
            Playthrough = 1,
            // 挑一個帶條件的事件進來，才生得出 requirements.checks
            Stats = { ["道德"] = 8 },
            // 位置要往前推過第一件配裝的取得處（a01-12，order 120），loadout 才不會是空的
            CompletedEventIds = { "a01-12" },
        };

        var response = await client.PostAsJsonAsync("/api/plan", request, Json);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = json.RootElement;

        Assert.Multiple(() =>
        {
            foreach (var name in (string[])
                ["position", "upcoming", "deferred", "excluded", "missables", "morality", "loadout"])
            {
                Assert.That(root.TryGetProperty(name, out _), Is.True, $"少了 {name}");
            }

            Assert.That(root.GetProperty("missables").TryGetProperty("pendingInRegion", out _), Is.True);
            Assert.That(root.GetProperty("morality").TryGetProperty("currentMorality", out _), Is.True);

            // IsMet 與 Blocking 是唯讀計算屬性，前端整個「還差什麼」都靠它們
            var outcome = root.GetProperty("upcoming")[0].GetProperty("requirements");
            Assert.That(outcome.TryGetProperty("isMet", out _), Is.True);
            Assert.That(outcome.TryGetProperty("blocking", out _), Is.True);

            // 五袋都只給 id：內容走 GET /api/events 與 /api/loadout，前端自己接起來。
            // 這一條要是紅了，代表事件內容又跑回這支 POST 裡了。
            var first = root.GetProperty("upcoming")[0];
            Assert.That(first.GetProperty("eventId").GetString(), Is.Not.Empty);
            Assert.That(first.TryGetProperty("event", out _), Is.False, "計畫不該再夾整則事件");
            Assert.That(first.GetProperty("placement").ValueKind, Is.EqualTo(JsonValueKind.String));

            Assert.That(
                root.GetProperty("missables").GetProperty("pendingInRegion").ValueKind,
                Is.EqualTo(JsonValueKind.Array));

            var advice = root.GetProperty("loadout")[0];
            Assert.That(advice.GetProperty("itemId").GetString(), Is.Not.Empty);
            Assert.That(advice.GetProperty("sourceEventId").GetString(), Is.Not.Empty);
            Assert.That(
                advice.GetProperty("obtained").ValueKind,
                Is.EqualTo(JsonValueKind.True).Or.EqualTo(JsonValueKind.False));

            // 列舉走字串：前端比對的是 'Unmet' 這種值，不是 0
            var check = root.GetProperty("upcoming")
                .EnumerateArray()
                .SelectMany(p => p.GetProperty("requirements").GetProperty("checks").EnumerateArray())
                .First();

            Assert.That(check.GetProperty("status").ValueKind, Is.EqualTo(JsonValueKind.String));
            Assert.That(
                check.GetProperty("requirement").GetProperty("operator").ValueKind,
                Is.EqualTo(JsonValueKind.String));
            Assert.That(check.GetProperty("message").GetString(), Is.Not.Empty);
        });
    }

    [Test]
    public async Task 配裝表_api_每一項都說得出出自哪一篇()
    {
        // /loadout 頁只拿得到這支端點給的東西，沒有第二次請求可以補標題與篇號
        var client = _factory.CreateClient();

        var entries = await client.GetFromJsonAsync<List<LoadoutEntry>>("/api/loadout", Json);

        Assert.That(entries, Is.Not.Null.And.Not.Empty);
        Assert.Multiple(() =>
        {
            Assert.That(entries!.Select(e => e.Item.Id), Is.Unique);
            Assert.That(entries, Has.All.Matches<LoadoutEntry>(
                e => !string.IsNullOrWhiteSpace(e!.SourceTitle) && e.SourceArticle >= 0));
            Assert.That(entries.Where(e => e.Item.Endgame), Is.Not.Empty, "終局配置表是空的");
        });
    }

    [Test]
    public void 終局配置表五類都有東西_不是只填了武功()
    {
        // 使用者要的是一整套「該帶什麼」。只有武功的話那張表等於沒回答問題。
        var endgame = Dataset.Loadout
            .Where(i => i.Endgame)
            .Select(i => i.Category)
            .Distinct()
            .ToList();

        Assert.That(
            endgame,
            Is.SupersetOf(new[]
            {
                LoadoutCategory.武功,
                LoadoutCategory.心法,
                LoadoutCategory.裝備,
            }));
    }

    [Test]
    public void 武學圖鑑每一類的筆數都對得上封面那張表()
    {
        // 這是唯一抓得到「整列漏謄」的網子。原表是 27 張截圖、375 列，逐列謄的過程中
        // 少抄一行不會有任何一條驗證規則紅——剩下的 374 筆每一筆都還是合法的。
        // 封面那張表自己列了每一類的總數，拿它當外部對照：某一類少 1，就是那一類橫跨的
        // 那幾頁裡有一列沒進來，回去對那幾張圖。
        var counts = Dataset.Wuxue
            .GroupBy(w => w.Category)
            .ToDictionary(g => g.Key, g => g.Count());

        Assert.Multiple(() =>
        {
            Assert.That(counts, Is.EqualTo(new Dictionary<WuxueCategory, int>
            {
                [WuxueCategory.劍法] = 66,
                [WuxueCategory.刀法] = 28,
                [WuxueCategory.棍法] = 23,
                [WuxueCategory.拳掌] = 55,
                [WuxueCategory.指法] = 26,
                [WuxueCategory.特殊] = 41,
                [WuxueCategory.音律] = 16,
                [WuxueCategory.暗器] = 25,
                [WuxueCategory.功法] = 77,
                [WuxueCategory.絕學] = 18,
            }));

            Assert.That(Dataset.Wuxue, Has.Count.EqualTo(375));
            Assert.That(Dataset.Wuxue.Count(w => !w.Implemented), Is.EqualTo(26), "未實裝的部數");

            // 27 張圖一張一個檔，每一頁都得有東西。整個檔案漏掉的話上面那幾條也會紅，
            // 但這一條直接說得出是第幾頁。
            Assert.That(
                Dataset.Wuxue.Select(w => w.Page).Distinct().OrderBy(p => p),
                Is.EqualTo(Enumerable.Range(1, 27)));
        });
    }

    [Test]
    public void 圖鑑收得比配裝表多_而且重疊的那些對得起來()
    {
        // 兩份東西的分工：配裝表是終局策展清單（該帶什麼），圖鑑是全部（有什麼）。
        // 圖鑑要是變成配裝表的子集，這一頁就沒有存在的理由了。
        var wuxue = Dataset.Wuxue.Select(w => w.Id).ToHashSet();
        var recommended = Dataset.Loadout
            .Where(i => i.Category is LoadoutCategory.武功 or LoadoutCategory.心法)
            .Select(i => i.Id)
            .ToHashSet();

        Assert.Multiple(() =>
        {
            Assert.That(wuxue.Except(recommended), Is.Not.Empty, "圖鑑該有配裝表沒收的那些");

            // 前端的「攻略推薦」標就是這個交集。整個空掉代表兩邊的名字寫法跑掉了
            // （簡繁、或是「劍法」跟「劍法(書)」這種尾綴），那個標會整排消失卻不報錯。
            Assert.That(wuxue.Intersect(recommended).Count(), Is.GreaterThan(50), "兩邊對得上的太少，八成是名字寫法不一致");
        });
    }

    [Test]
    public async Task 武學_api_把條件拆成算得動的與只能照登的兩堆()
    {
        // 前端不該再寫一份 Requirement 剖析器，所以拆在這裡。「目前可學」只拿 stats 去比，
        // 「特性·佛家根基」這種沒有數值的前提進 notes，畫得出來但不參與計算——
        // 要是它掉進 stats，前端會把它當成「你還學不起來」，整批佛門武學就被篩掉了。
        var client = _factory.CreateClient();

        var rows = await client.GetFromJsonAsync<List<WuxueRow>>("/api/wuxue", Json);

        Assert.That(rows, Is.Not.Null.And.Not.Empty);
        Assert.Multiple(() =>
        {
            Assert.That(rows!.Select(r => r.Entry.Id), Is.Unique);
            Assert.That(rows, Has.Count.EqualTo(Dataset.Wuxue.Count));

            // 拆完不能少東西：兩堆加起來就是原文那幾條
            Assert.That(rows, Has.All.Matches<WuxueRow>(
                r => r!.Stats.Count + r.Notes.Count == r.Entry.Requires.Count));

            Assert.That(rows.SelectMany(r => r.Stats), Is.Not.Empty, "沒有任何條件解析得出來");
            Assert.That(rows.Any(r => r.Recommended), Is.True, "攻略推薦的標整排都沒有");
            Assert.That(rows.Any(r => !r.Entry.Implemented), Is.True, "未實裝的那些沒送出來");
        });
    }

    [Test]
    public void 武學的條件不會出現漏掉比較符號的裸數字()
    {
        // 原表自己就混著寫：「無上瑜伽密乘」的【條件】是「臂力30」，同一個門檻在【獲取】
        // 卻寫「臂力≥30」。少了符號的那些解析不出來，會掉進 notes——畫面上看得到條件，
        // 「目前可學」卻當它不存在，於是學不起來的東西被算成學得起來。
        //
        // 驗證器抓不到它：沒有符號就不算格式錯誤，「特性·佛家根基」也是這樣進來的。
        // 用「結尾是數字」認得出兩者的差別——沒有數值的前提結尾都是字。
        var bare = Dataset.Wuxue
            .SelectMany(w => w.Requires.Select(need => (w.Id, Need: need)))
            .Where(x => char.IsAsciiDigit(x.Need[^1]) && !x.Need.Any(ch => ch is '≥' or '≤' or '>' or '<' or '='))
            .Select(x => $"{x.Id}：{x.Need}")
            .ToList();

        Assert.That(bare, Is.Empty, () => $"這些條件少了比較符號：{string.Join("、", bare)}");
    }

    [Test]
    public void 隊友名冊每條路線的人數都對得上封面那張表()
    {
        // 跟武學圖鑑那條同一個道理：少謄一列，剩下的 99 筆每一筆都還是合法的。〈隊友篇〉的
        // 封面列了每條路線有幾個人，拿它當外部對照。跨線的人每條線各算一次，所以合計是
        // 120 而不是 100。
        var counts = Dataset.Companions
            .SelectMany(c => c.Routes)
            .GroupBy(r => r)
            .ToDictionary(g => g.Key, g => g.Count());

        Assert.Multiple(() =>
        {
            Assert.That(counts, Is.EqualTo(new Dictionary<string, int>
            {
                ["破廟線"] = 50,
                ["羽衣線"] = 5,
                ["金烏線"] = 9,
                ["少林寺線"] = 9,
                ["全真線"] = 5,
                ["衡山線"] = 6,
                ["東書線"] = 9,
                ["西博線"] = 5,
                ["北孤線"] = 2,
                ["小江東線"] = 20,
            }));

            Assert.That(Dataset.Companions, Has.Count.EqualTo(100));

            // 15 張圖一張一個檔：第 1 張開頭那列是說明，所以只有 6 名；最後一張剩 3 名。
            // 路線人數對了但這條紅，就是有人被謄進了隔壁那一頁。
            Assert.That(
                Dataset.Companions.GroupBy(c => c.Page).OrderBy(g => g.Key).Select(g => (g.Key, g.Count())),
                Is.EqualTo(Enumerable.Range(1, 15).Select(page => (page, page switch { 1 => 6, 15 => 3, _ => 7 }))));

            // 列號跳號的話，圖示會從那一格起整排對到下一個人
            Assert.That(
                Dataset.Companions
                    .GroupBy(c => c.Page)
                    .Where(g => !g.Select(c => c.Row).Order().SequenceEqual(Enumerable.Range(1, g.Count())))
                    .Select(g => g.Key),
                Is.Empty,
                "這幾頁的列號沒有從 1 連號排下去");
        });
    }

    [Test]
    public void 招不到與圖鑑外的就是原表標的那幾位()
    {
        // 旗標只照原表的字面，不是謄寫的人自己判斷。這幾位是名冊上僅有的特例，寫死在這裡，
        // 哪天有人順手多標一個就會紅。
        Assert.Multiple(() =>
        {
            Assert.That(
                Dataset.Companions.Where(c => !c.Recruitable).Select(c => c.Id),
                Is.EquivalentTo(new[] { "林風眠", "獨孤涉", "宮衍行" }));
            Assert.That(
                Dataset.Companions.Where(c => c.OutsideCodex).Select(c => c.Id),
                Is.EquivalentTo(new[] { "吳米可", "菜園老僧" }));
        });
    }

    [Test]
    public void 攻略推薦就是原文明講好用的那十三位()
    {
        // 推薦是從 22 篇原文裡找出來的正面評語，不是謄寫的人的眼光，所以名單是固定的。
        // 引文有沒有逐字照抄歸驗證器管；這裡管的是沒有人被悄悄加進來或拿掉。
        Assert.That(
            Dataset.Companions.Where(c => c.Recommend is not null).Select(c => c.Id),
            Is.EquivalentTo(new[]
            {
                "夜希夷", "王害風", "靈蹤禪師", "夜笠辰", "包狗兒", "黑無常", "紫髯龍王",
                "小雪球", "石彥章", "坦夫", "麻姑", "南無量劍神", "北白地劍神",
            }));
    }

    [Test]
    public void 隊友圖示資料夾裡沒有沒人用的檔()
    {
        // 驗證器只查得到「每個人的圖在不在」，查不到反方向：重裁時列號改了，舊檔名還留在
        // 資料夾裡，出貨時就多帶一張誰都不是的臉。這種檔不會讓任何東西壞掉，所以只有這條抓得到。
        var environment = _factory.Services.GetRequiredService<IWebHostEnvironment>();
        var folder = Path.Combine(environment.WebRootPath, "img", "companions");

        var used = Dataset.Companions.Select(c => Path.GetFileName(c.Portrait)).ToHashSet();
        var orphans = Directory.EnumerateFiles(folder)
            .Select(f => Path.GetFileName(f))
            .Where(f => !used.Contains(f))
            .ToList();

        Assert.That(orphans, Is.Empty, () => $"沒人用的圖示：{string.Join("、", orphans)}");
    }

    [Test]
    public async Task 隊友_api_入隊與推薦都解析成事件標題與篇號()
    {
        // 列表畫「對應事件：「標題」・第 N 篇」只靠這包，沒有第二次請求可以補
        var client = _factory.CreateClient();

        var rows = await client.GetFromJsonAsync<List<CompanionRow>>("/api/companions", Json);

        Assert.That(rows, Is.Not.Null.And.Not.Empty);
        Assert.Multiple(() =>
        {
            Assert.That(rows!.Select(r => r.Entry.Id), Is.Unique);
            Assert.That(rows, Has.Count.EqualTo(Dataset.Companions.Count));

            // 驗證器保證每個 join 都有選項給得到，所以每個都至少落在一則事件上
            Assert.That(
                rows.Where(r => r.Entry.Joins.Except(r.Joins.Select(j => j.Unlock)).Any()).Select(r => r.Entry.Id),
                Is.Empty,
                "這幾位有 join 沒解析出事件");

            Assert.That(
                rows.SelectMany(r => r.Joins),
                Has.All.Matches<CompanionJoin>(j =>
                    Dataset.FindEvent(j!.EventId) is { } e && e.Title == j.EventTitle && e.Article == j.Article));

            Assert.That(
                rows.Where(r => r.Entry.Recommend is not null && r.Recommend is null).Select(r => r.Entry.Id),
                Is.Empty,
                "這幾位有推薦卻沒解析出出處");

            // 兩種認法前端都用得到：落在分歧上的看記下的選擇，其餘的看勾了完成
            Assert.That(
                rows.SelectMany(r => r.Joins).Select(j => j.Branch).Distinct(),
                Is.EquivalentTo(new[] { true, false }));
        });
    }

    [Test]
    public async Task 隊友的_JSON_欄位名稱跟前端手抄的那份型別對得上()
    {
        // 理由同計畫那條：api/companions.ts 是照著 C# 手抄的。portrait 是唯讀計算屬性，
        // 哪天被標成 JsonIgnore，整欄圖示會靜靜變成破圖。
        var client = _factory.CreateClient();
        using var json = JsonDocument.Parse(await client.GetStringAsync("/api/companions"));

        var rows = json.RootElement.EnumerateArray().ToList();
        var zhuQian = rows.Single(r => r.GetProperty("entry").GetProperty("id").GetString() == "朱謙");

        Assert.Multiple(() =>
        {
            var entry = zhuQian.GetProperty("entry");
            foreach (var name in (string[])
                ["id", "title", "aliases", "page", "row", "routes", "outsideCodex", "stats", "traits", "wuxue",
                 "join", "recruitable", "leaves", "filler", "joins", "portrait"])
            {
                Assert.That(entry.TryGetProperty(name, out _), Is.True, $"entry 少了 {name}");
            }

            Assert.That(entry.GetProperty("portrait").GetString(), Is.EqualTo("img/companions/10-1.jpg"));

            // 數值的 key 是原表的欄名，順序也是原表的——命名原則或換成排序過的字典都不能動到它
            Assert.That(
                entry.GetProperty("stats").EnumerateObject().Select(p => p.Name).Take(3),
                Is.EqualTo(new[] { "等級", "氣血", "內力" }));

            var join = zhuQian.GetProperty("joins")[0];
            foreach (var name in (string[])["unlock", "eventId", "eventTitle", "article", "branch"])
            {
                Assert.That(join.TryGetProperty(name, out _), Is.True, $"joins[] 少了 {name}");
            }

            var recommend = rows
                .Select(r => r.GetProperty("recommend"))
                .First(r => r.ValueKind == JsonValueKind.Object);
            foreach (var name in (string[])["quote", "eventId", "eventTitle", "article"])
            {
                Assert.That(recommend.TryGetProperty(name, out _), Is.True, $"recommend 少了 {name}");
            }
        });
    }

    [Test]
    public void 每個分級都有事件_沒有哪一類被漏標()
    {
        // 每一筆都是手標的。整類都空掉多半是標漏了，而不是攻略裡真的沒有。
        var unused = Enum.GetValues<EventKind>()
            .Where(kind => !Dataset.Events.Any(e => e.Kind == kind))
            .ToList();

        Assert.That(unused, Is.Empty, () => $"沒有任何事件標成：{string.Join("、", unused)}");
    }

    [Test]
    public void 錯過型事件不會被藏進瑣事或開局()
    {
        // 前端把瑣事與開局收起來，唯一的例外是 missable。標成那兩類的錯過型事件雖然
        // 還是顯示得出來，但那代表分級標錯了——錯過型的東西不可能是「順手撿的垃圾」。
        var hidden = Dataset.Events
            .Where(e => e.Missable && e.Kind is EventKind.瑣事 or EventKind.開局)
            .Select(e => e.Id)
            .ToList();

        Assert.That(hidden, Is.Empty, () => $"這些錯過型事件的分級標錯了：{string.Join("、", hidden)}");
    }

    [Test]
    public async Task 第一周目_二周目限定的事件被標成本周目拿不到()
    {
        var client = _factory.CreateClient();
        var request = new PlayerStateRequest { Playthrough = 1 };

        var response = await client.PostAsJsonAsync("/api/plan", request, Json);
        var plan = await response.Content.ReadFromJsonAsync<PlanResponse>(Json);

        // a01-05 是行商繼承，二周目才有
        Assert.That(
            plan!.Excluded.Select(x => x.EventId),
            Does.Contain("a01-05"));
    }

    [Test]
    public async Task 走木晚風告白的人_後面三個道德檢查點自動降一點()
    {
        // 南婆那題（a11-37）選冷漠才有告白，代價是少 1 點道德，而整條時間軸是照選俠義推的。
        // 沒有這組變體的話，走告白的人從第 12 篇起會一路被誤報成「你漏拿了」。
        var client = _factory.CreateClient();
        var plain = new PlayerStateRequest { Stats = { ["道德"] = 34 } };
        var confessed = new PlayerStateRequest
        {
            Stats = { ["道德"] = 34 },
            Unlocks = { "木晚風告白" },
        };

        var a = await (await client.PostAsJsonAsync("/api/plan", plain, Json))
            .Content.ReadFromJsonAsync<PlanResponse>(Json);
        var b = await (await client.PostAsJsonAsync("/api/plan", confessed, Json))
            .Content.ReadFromJsonAsync<PlanResponse>(Json);

        string TargetOf(PlanResponse? plan, string id) =>
            plan!.Morality.Checkpoints.Single(c => c.Checkpoint.Id == id).Checkpoint.Target;

        Assert.Multiple(() =>
        {
            Assert.That(TargetOf(a, "m12-崆峒告知"), Is.EqualTo("道德≥34"));
            Assert.That(TargetOf(b, "m12-崆峒告知"), Is.EqualTo("道德≥33"));
            Assert.That(TargetOf(b, "m13-昆彌之虛前"), Is.EqualTo("道德≥34"));
            Assert.That(TargetOf(b, "m14-結局留檔前"), Is.EqualTo("道德≥35"));

            // 第 11 篇那個本來就是 ≥30，兩條線都落在 30 以上，不必分開算
            Assert.That(TargetOf(b, "m11-聽琴閣"), Is.EqualTo(TargetOf(a, "m11-聽琴閣")));

            // 同樣的 34 點，一邊剛好達標、一邊還差 1——這正是這組變體要買到的東西
            var strict = a!.Morality.Checkpoints.Single(c => c.Checkpoint.Id == "m14-結局留檔前");
            var lenient = b!.Morality.Checkpoints.Single(c => c.Checkpoint.Id == "m12-崆峒告知");
            Assert.That(strict.Status, Is.EqualTo(RequirementStatus.Unmet));
            Assert.That(lenient.Status, Is.EqualTo(RequirementStatus.Met));
        });
    }

    [Test]
    public async Task 走全真線的人看不到東書那一半()
    {
        // 第 15 篇起是 11 條互斥路線，漏填 routes 的事件會對所有路線都顯示。
        // 驗證器只管路線名對不對、有沒有排在分歧之前，管不到「實際回應裡有沒有濾掉」，
        // 所以這條從端點打進去驗，第 16–21 篇每一篇都會再跑一次。
        var client = _factory.CreateClient();
        var request = new PlayerStateRequest { Playthrough = 1, Routes = { "全真線" } };

        var response = await client.PostAsJsonAsync("/api/plan", request, Json);
        var plan = await response.Content.ReadFromJsonAsync<PlanResponse>(Json);

        Assert.That(plan, Is.Not.Null);

        var visible = plan!.Upcoming.Concat(plan.Deferred)
            .Select(p => p.EventId)
            .ToHashSet();
        var excluded = plan.Excluded.ToDictionary(x => x.EventId);

        Assert.Multiple(() =>
        {
            Assert.That(visible, Does.Contain("a15-04"), "全真線的入門三書該看得到");
            Assert.That(visible, Does.Not.Contain("a15-26"), "東書線的入門三書不該出現");

            Assert.That(excluded.ContainsKey("a15-26"), Is.True, "濾掉不等於靜靜消失，要說明為什麼");
            Assert.That(excluded["a15-26"].Reason, Is.EqualTo(ExclusionReason.RouteMismatch));

            // 分歧點本身不填 routes——還沒選就看得到才叫分歧
            Assert.That(visible, Does.Contain("a15-03"));
            Assert.That(visible, Does.Contain("a15-24"));

            Assert.That(
                Dataset.Events
                    .Where(e => e.Routes.Contains("東書線"))
                    .Select(e => e.Id),
                Has.All.Matches<string>(id => !visible.Contains(id!)),
                "東書線專屬的事件一件都不該漏進來");
        });
    }

    [Test]
    public async Task 計畫只回_id_不夾內容_所以整包壓得住()
    {
        // 這支是 POST，玩家每勾一件事就重來一次，快取不了——所以它的大小是唯一會一直付的成本。
        // 拆開之前是 877 KB（同一則事件在五袋裡各一份完整拷貝），六篇還沒謄。
        // 上限抓 250 KB：現在遠低於它，第 16–21 篇再長也不該撞到；撞到就代表內容又漏回來了。
        var client = _factory.CreateClient();
        var request = new PlayerStateRequest { Playthrough = 1 };

        var response = await client.PostAsJsonAsync("/api/plan", request, Json);
        var bytes = (await response.Content.ReadAsByteArrayAsync()).Length;

        Assert.That(bytes, Is.LessThan(250_000), $"/api/plan 回應 {bytes:N0} bytes");
    }

    [TestCase("/api/events")]
    [TestCase("/api/loadout")]
    [TestCase("/api/wuxue")]
    [TestCase("/api/companions")]
    public async Task 內容那幾包帶_ETag_第二次只回_304(string url)
    {
        // 內容整個部署期間不變，前端拿一次就夠。這是拆開 /api/plan 之後另一半的省法：
        // 少掉的那 800 KB 不能變成每次載入都重抓一次的 800 KB。
        // 武學那包約 300 KB，全靠這條才敢不分頁。
        var client = _factory.CreateClient();

        var first = await client.GetAsync(url);
        var etag = first.Headers.ETag;

        Assert.That(etag, Is.Not.Null, $"{url} 沒給 ETag");

        client.DefaultRequestHeaders.IfNoneMatch.Add(etag!);
        var second = await client.GetAsync(url);

        Assert.Multiple(() =>
        {
            Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(second.StatusCode, Is.EqualTo(HttpStatusCode.NotModified));
            Assert.That(first.Headers.CacheControl?.NoCache, Is.True, "檔名沒帶雜湊，不能讓人拿著舊的不放");
        });
    }
}
