using DragonAndEagle.Api.Models;
using DragonAndEagle.Api.Rules;

namespace DragonAndEagle.Api.Tests.Rules;

[TestFixture]
public class MissableDetectorTests
{
    private MissableDetector _detector = null!;

    [SetUp]
    public void SetUp() => _detector = new MissableDetector();

    private static GuideEvent[] JingxiangThenJiangdong() =>
    [
        GuideEventBuilder.An("jx-1").In("荊襄").At(100),
        GuideEventBuilder.An("jx-2").In("荊襄").At(110).ThatIsMissable(),
        GuideEventBuilder.An("jx-3").In("荊襄").At(120).ThatIsMissable(),
        GuideEventBuilder.An("jd-1").In("江東").At(200).ThatIsMissable(),
    ];

    [Test]
    public void 還沒做任何事時_位置為起點()
    {
        var position = _detector.Locate(JingxiangThenJiangdong(), PlayerStateBuilder.A());

        Assert.That(position, Is.EqualTo(ProgressPosition.Start));
    }

    [Test]
    public void 位置取已完成事件中順序最大的那個()
    {
        var state = PlayerStateBuilder.A().HavingDone("jx-1", "jx-3");

        var position = _detector.Locate(JingxiangThenJiangdong(), state);

        Assert.Multiple(() =>
        {
            Assert.That(position.Order, Is.EqualTo(120));
            Assert.That(position.Region, Is.EqualTo("荊襄"));
        });
    }

    [Test]
    public void 走過頭又沒做的錯過型事件_列為已逾期()
    {
        // 做到江東了，但荊襄的 jx-2 沒做
        var state = PlayerStateBuilder.A().HavingDone("jx-1", "jx-3", "jd-1");

        var report = _detector.Detect(JingxiangThenJiangdong(), state);

        Assert.That(report.Overdue.Select(e => e.Id), Is.EqualTo(new[] { "jx-2" }));
    }

    [Test]
    public void 已完成的錯過型事件_不再警示()
    {
        var state = PlayerStateBuilder.A().HavingDone("jx-1", "jx-2", "jx-3", "jd-1");

        var report = _detector.Detect(JingxiangThenJiangdong(), state);

        Assert.Multiple(() =>
        {
            Assert.That(report.Overdue, Is.Empty);
            Assert.That(report.PendingInRegion, Is.Empty);
        });
    }

    [Test]
    public void 非錯過型事件_就算沒做也不警示()
    {
        // jx-1 不是 missable，做到 jx-3 也不該被抓出來
        var state = PlayerStateBuilder.A().HavingDone("jx-3");

        var report = _detector.Detect(JingxiangThenJiangdong(), state);

        Assert.That(report.Overdue.Concat(report.PendingInRegion).Select(e => e.Id), Does.Not.Contain("jx-1"));
    }

    [Test]
    public void 目前地區還沒做的錯過型事件_列為離開前待辦()
    {
        var state = PlayerStateBuilder.A().HavingDone("jx-1");

        var report = _detector.Detect(JingxiangThenJiangdong(), state);

        Assert.Multiple(() =>
        {
            Assert.That(report.PendingInRegion.Select(e => e.Id), Is.EqualTo(new[] { "jx-2", "jx-3" }));
            Assert.That(report.Overdue, Is.Empty);
        });
    }

    [Test]
    public void 離開前待辦不含其他地區()
    {
        var state = PlayerStateBuilder.A().HavingDone("jx-1");

        var report = _detector.Detect(JingxiangThenJiangdong(), state);

        Assert.That(report.PendingInRegion.Select(e => e.Id), Does.Not.Contain("jd-1"));
    }

    [Test]
    public void 逾期清單依順序排列_先錯過的排前面()
    {
        GuideEvent[] events =
        [
            GuideEventBuilder.An("a").In("荊襄").At(130).ThatIsMissable(),
            GuideEventBuilder.An("b").In("荊襄").At(110).ThatIsMissable(),
            GuideEventBuilder.An("done").In("江東").At(200),
        ];
        var state = PlayerStateBuilder.A().HavingDone("done");

        var report = _detector.Detect(events, state);

        Assert.That(report.Overdue.Select(e => e.Id), Is.EqualTo(new[] { "b", "a" }));
    }

    [Test]
    public void 還沒開始玩時_不報逾期只報第一個地區的待辦()
    {
        var report = _detector.Detect(JingxiangThenJiangdong(), PlayerStateBuilder.A());

        Assert.Multiple(() =>
        {
            Assert.That(report.Overdue, Is.Empty);
            Assert.That(report.PendingInRegion, Is.Empty, "還沒定位到任何地區，不該硬猜");
        });
    }

    [Test]
    public void 空清單不會爆()
    {
        var report = _detector.Detect([], PlayerStateBuilder.A());

        Assert.Multiple(() =>
        {
            Assert.That(report.Overdue, Is.Empty);
            Assert.That(report.PendingInRegion, Is.Empty);
        });
    }
}
