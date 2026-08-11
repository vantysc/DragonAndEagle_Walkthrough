using DragonAndEagle.Api.Models;
using DragonAndEagle.Api.Rules;

namespace DragonAndEagle.Api.Tests.Rules;

[TestFixture]
public class PlaythroughFilterTests
{
    private PlaythroughFilter _filter = null!;

    [SetUp]
    public void SetUp() => _filter = new PlaythroughFilter();

    [Test]
    public void 第一周目_濾掉需要二周目的事件()
    {
        GuideEvent normal = GuideEventBuilder.An("a");
        GuideEvent ngPlus = GuideEventBuilder.An("b").NewGamePlusOnly();

        var result = _filter.Apply([normal, ngPlus], PlayerStateBuilder.A().OnPlaythrough(1));

        Assert.Multiple(() =>
        {
            Assert.That(result.Available.Select(e => e.Id), Is.EqualTo(new[] { "a" }));
            Assert.That(result.Excluded.Single().Event.Id, Is.EqualTo("b"));
            Assert.That(result.Excluded.Single().Reason, Is.EqualTo(ExclusionReason.NewGamePlusOnly));
        });
    }

    [Test]
    public void 第一周目_被濾掉的事件要說明是本周目拿不到()
    {
        GuideEvent ngPlus = GuideEventBuilder.An("b").NewGamePlusOnly();

        var result = _filter.Apply([ngPlus], PlayerStateBuilder.A().OnPlaythrough(1));

        Assert.That(result.Excluded.Single().Message, Does.Contain("周目"));
    }

    [Test]
    public void 第二周目_二周目內容全開()
    {
        GuideEvent normal = GuideEventBuilder.An("a");
        GuideEvent ngPlus = GuideEventBuilder.An("b").NewGamePlusOnly();

        var result = _filter.Apply([normal, ngPlus], PlayerStateBuilder.A().OnPlaythrough(2));

        Assert.Multiple(() =>
        {
            Assert.That(result.Available.Select(e => e.Id), Is.EqualTo(new[] { "a", "b" }));
            Assert.That(result.Excluded, Is.Empty);
        });
    }

    [Test]
    public void 出身不符_濾掉專屬事件()
    {
        GuideEvent shared = GuideEventBuilder.An("a");
        GuideEvent bandit = GuideEventBuilder.An("b").ExclusiveToOrigin("山賊");

        var result = _filter.Apply([shared, bandit], PlayerStateBuilder.A().FromOrigin("書生"));

        Assert.Multiple(() =>
        {
            Assert.That(result.Available.Select(e => e.Id), Is.EqualTo(new[] { "a" }));
            Assert.That(result.Excluded.Single().Reason, Is.EqualTo(ExclusionReason.OriginMismatch));
            Assert.That(result.Excluded.Single().Message, Does.Contain("山賊"));
        });
    }

    [Test]
    public void 出身相符_保留專屬事件()
    {
        GuideEvent bandit = GuideEventBuilder.An("b").ExclusiveToOrigin("山賊");

        var result = _filter.Apply([bandit], PlayerStateBuilder.A().FromOrigin("山賊"));

        Assert.That(result.Available.Select(e => e.Id), Is.EqualTo(new[] { "b" }));
    }

    // 玩家還沒告訴我們出身時，寧可全部列出來讓他自己看，也不要偷偷藏起可能拿得到的內容
    [Test]
    public void 出身未填_保留所有專屬事件()
    {
        GuideEvent bandit = GuideEventBuilder.An("b").ExclusiveToOrigin("山賊");
        GuideEvent scholar = GuideEventBuilder.An("c").ExclusiveToOrigin("書生");

        var result = _filter.Apply([bandit, scholar], PlayerStateBuilder.A());

        Assert.Multiple(() =>
        {
            Assert.That(result.Available, Has.Count.EqualTo(2));
            Assert.That(result.Excluded, Is.Empty);
        });
    }

    [Test]
    public void 二周目限定又出身不符時_以周目為主要原因()
    {
        GuideEvent both = GuideEventBuilder.An("b").NewGamePlusOnly().ExclusiveToOrigin("山賊");

        var result = _filter.Apply([both], PlayerStateBuilder.A().OnPlaythrough(1).FromOrigin("書生"));

        Assert.That(result.Excluded.Single().Reason, Is.EqualTo(ExclusionReason.NewGamePlusOnly));
    }

    [Test]
    public void 空清單不會爆()
    {
        var result = _filter.Apply([], PlayerStateBuilder.A());

        Assert.Multiple(() =>
        {
            Assert.That(result.Available, Is.Empty);
            Assert.That(result.Excluded, Is.Empty);
        });
    }
}

[TestFixture]
public class RouteFilterTests
{
    private RouteFilter _filter = null!;

    [SetUp]
    public void SetUp() => _filter = new RouteFilter();

    [Test]
    public void 沒標路線的事件_不分路線都保留()
    {
        GuideEvent common = GuideEventBuilder.An("a");

        var result = _filter.Apply([common], PlayerStateBuilder.A().OnRoute("江湖線"));

        Assert.That(result.Available.Select(e => e.Id), Is.EqualTo(new[] { "a" }));
    }

    [Test]
    public void 走江湖線時_濾掉羽衣線事件()
    {
        GuideEvent jianghu = GuideEventBuilder.An("a").OnRoute("江湖線");
        GuideEvent yuyi = GuideEventBuilder.An("b").OnRoute("羽衣線");

        var result = _filter.Apply([jianghu, yuyi], PlayerStateBuilder.A().OnRoute("江湖線"));

        Assert.Multiple(() =>
        {
            Assert.That(result.Available.Select(e => e.Id), Is.EqualTo(new[] { "a" }));
            Assert.That(result.Excluded.Single().Reason, Is.EqualTo(ExclusionReason.RouteMismatch));
            Assert.That(result.Excluded.Single().Message, Does.Contain("羽衣線"));
        });
    }

    [Test]
    public void 事件橫跨多條路線時_只要有一條走到就保留()
    {
        GuideEvent shared = GuideEventBuilder.An("a").OnRoute("江湖線", "羽衣線");

        var result = _filter.Apply([shared], PlayerStateBuilder.A().OnRoute("羽衣線"));

        Assert.That(result.Available.Select(e => e.Id), Is.EqualTo(new[] { "a" }));
    }

    [Test]
    public void 同時走多條路線時_各線事件都保留()
    {
        GuideEvent poMiao = GuideEventBuilder.An("a").OnRoute("破廟線");
        GuideEvent jianghu = GuideEventBuilder.An("b").OnRoute("江湖線");
        GuideEvent yuyi = GuideEventBuilder.An("c").OnRoute("羽衣線");

        var result = _filter.Apply([poMiao, jianghu, yuyi], PlayerStateBuilder.A().OnRoute("破廟線", "江湖線"));

        Assert.Multiple(() =>
        {
            Assert.That(result.Available.Select(e => e.Id), Is.EqualTo(new[] { "a", "b" }));
            Assert.That(result.Excluded.Single().Event.Id, Is.EqualTo("c"));
        });
    }

    // 路線多半要玩到中期才分岔，還沒分岔前不該把任何一邊藏起來
    [Test]
    public void 還沒選定任何路線時_全部保留()
    {
        GuideEvent jianghu = GuideEventBuilder.An("a").OnRoute("江湖線");
        GuideEvent yuyi = GuideEventBuilder.An("b").OnRoute("羽衣線");

        var result = _filter.Apply([jianghu, yuyi], PlayerStateBuilder.A());

        Assert.Multiple(() =>
        {
            Assert.That(result.Available, Has.Count.EqualTo(2));
            Assert.That(result.Excluded, Is.Empty);
        });
    }
}
