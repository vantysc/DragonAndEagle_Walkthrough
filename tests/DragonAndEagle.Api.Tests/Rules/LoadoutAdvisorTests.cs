using DragonAndEagle.Api.Models;
using DragonAndEagle.Api.Rules;

namespace DragonAndEagle.Api.Tests.Rules;

[TestFixture]
public class LoadoutAdvisorTests
{
    private LoadoutAdvisor _advisor = null!;

    [SetUp]
    public void SetUp() => _advisor = new LoadoutAdvisor(new RequirementEvaluator());

    private static readonly GuideEvent[] Events =
    [
        GuideEventBuilder.An("a02-04").In("江東").At(100),
        GuideEventBuilder.An("a05-05").In("江東").At(500),
    ];

    private static LoadoutItem Item(
        string id,
        string fromEvent,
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

    private IReadOnlyList<LoadoutAdvice> Advise(
        LoadoutItem[] loadout, PlayerState state, int positionOrder) =>
        _advisor.Advise(loadout, Events, state, new ProgressPosition(positionOrder, "江東"));

    [Test]
    public void 還沒走到的東西不列_那只是劇透()
    {
        var advice = Advise([Item("羽衣寶典", "a05-05")], PlayerStateBuilder.A(), positionOrder: 100);

        Assert.That(advice, Is.Empty);
    }

    [Test]
    public void 走到了就列_不管勾了沒()
    {
        var advice = Advise([Item("緞面狐皮襖", "a02-04")], PlayerStateBuilder.A(), positionOrder: 500);

        Assert.Multiple(() =>
        {
            Assert.That(advice, Has.Count.EqualTo(1));
            Assert.That(advice[0].Obtained, Is.False);
        });
    }

    [Test]
    public void 來源事件勾掉了就標成已取得()
    {
        var state = PlayerStateBuilder.A().HavingDone("a02-04");

        var advice = Advise([Item("緞面狐皮襖", "a02-04")], state, positionOrder: 500);

        Assert.That(advice[0].Obtained, Is.True);
    }

    [Test]
    public void 條件沒到時說得出還差什麼()
    {
        // 「拿到了但道德 6 穿不了，先收著」正是最容易忘掉的那一種
        var state = PlayerStateBuilder.A().Morality(6);

        var advice = Advise([Item("緞面狐皮襖", "a02-04", requires: ["道德≤5"])], state, positionOrder: 500);

        Assert.Multiple(() =>
        {
            Assert.That(advice[0].Requirements.IsMet, Is.False);
            Assert.That(advice[0].Requirements.Blocking[0].Message, Does.Contain("超出 1"));
        });
    }

    [Test]
    public void 來源事件這周目拿不到時_配裝也跟著不列()
    {
        // availableEvents 是已經過周目／出身／路線過濾的那一份
        var advice = _advisor.Advise(
            [Item("緞面狐皮襖", "a02-04")],
            [],
            PlayerStateBuilder.A(),
            new ProgressPosition(500, "江東"));

        Assert.That(advice, Is.Empty);
    }

    [Test]
    public void 路線專屬的東西_走別條線就不列()
    {
        var state = PlayerStateBuilder.A().OnRoute("江湖線");

        var advice = Advise([Item("羽衣寶典", "a05-05", routes: ["羽衣線"])], state, positionOrder: 500);

        Assert.That(advice, Is.Empty);
    }

    [Test]
    public void 路線還沒選定前不篩_寧可多列()
    {
        var advice = Advise([Item("羽衣寶典", "a05-05", routes: ["羽衣線"])], PlayerStateBuilder.A(), 500);

        Assert.That(advice, Has.Count.EqualTo(1));
    }

    [Test]
    public void 最近拿到的排最前面()
    {
        var advice = Advise(
            [Item("緞面狐皮襖", "a02-04"), Item("羽衣寶典", "a05-05")],
            PlayerStateBuilder.A(),
            positionOrder: 500);

        Assert.That(advice.Select(a => a.Item.Id), Is.EqualTo(new[] { "羽衣寶典", "緞面狐皮襖" }));
    }
}
