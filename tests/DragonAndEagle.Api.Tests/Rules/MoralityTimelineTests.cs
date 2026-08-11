using DragonAndEagle.Api.Rules;

namespace DragonAndEagle.Api.Tests.Rules;

[TestFixture]
public class MoralityTimelineTests
{
    private MoralityTimeline _timeline = null!;

    [SetUp]
    public void SetUp() => _timeline = new MoralityTimeline();

    private static MoralityCheckpoint EarlyCap => new()
    {
        Id = "early",
        Label = "荊襄結束前",
        Order = 200,
        Target = "道德≤5",
        Reason = "收低道德隊友、開黑店購買權",
        RemedyWhenTooHigh = "做幾件缺德事把道德打下來",
    };

    private static MoralityCheckpoint LateTarget => new()
    {
        Id = "late",
        Label = "衡山派再興前",
        Order = 900,
        Target = "道德=25",
        Reason = "英雄鎧、天罡河魁陣、廚神秘籍",
        RemedyWhenTooLow = "行俠仗義把道德拉上來",
    };

    private static MoralityCheckpoint[] Both => [EarlyCap, LateTarget];

    [Test]
    public void 道德符合檢查點時_標為達標()
    {
        var report = _timeline.Evaluate([EarlyCap], PlayerStateBuilder.A().Morality(3), ProgressPosition.Start);

        var status = report.Checkpoints.Single();
        Assert.Multiple(() =>
        {
            Assert.That(report.CurrentMorality, Is.EqualTo(3));
            Assert.That(status.Status, Is.EqualTo(RequirementStatus.Met));
            Assert.That(status.Direction, Is.EqualTo(MoralityDirection.OnTarget));
            Assert.That(status.Gap, Is.Zero);
        });
    }

    [Test]
    public void 道德超過上限時_指出要降幾點並附上補救方法()
    {
        var report = _timeline.Evaluate([EarlyCap], PlayerStateBuilder.A().Morality(8), ProgressPosition.Start);

        var status = report.Checkpoints.Single();
        Assert.Multiple(() =>
        {
            Assert.That(status.Status, Is.EqualTo(RequirementStatus.Unmet));
            Assert.That(status.Direction, Is.EqualTo(MoralityDirection.NeedsLower));
            Assert.That(status.Gap, Is.EqualTo(3));
            Assert.That(status.Advice, Does.Contain("降").And.Contain("3"));
            Assert.That(status.Advice, Does.Contain("缺德事"), "有補救方法就要一起講");
        });
    }

    [Test]
    public void 道德低於目標時_指出要升幾點並附上補救方法()
    {
        var report = _timeline.Evaluate([LateTarget], PlayerStateBuilder.A().Morality(20), ProgressPosition.Start);

        var status = report.Checkpoints.Single();
        Assert.Multiple(() =>
        {
            Assert.That(status.Direction, Is.EqualTo(MoralityDirection.NeedsHigher));
            Assert.That(status.Gap, Is.EqualTo(5));
            Assert.That(status.Advice, Does.Contain("升").And.Contain("5"));
            Assert.That(status.Advice, Does.Contain("行俠仗義"));
        });
    }

    [Test]
    public void 定值檢查點_道德過高時方向是要降()
    {
        var report = _timeline.Evaluate([LateTarget], PlayerStateBuilder.A().Morality(30), ProgressPosition.Start);

        var status = report.Checkpoints.Single();
        Assert.Multiple(() =>
        {
            Assert.That(status.Direction, Is.EqualTo(MoralityDirection.NeedsLower));
            Assert.That(status.Gap, Is.EqualTo(5));
        });
    }

    [Test]
    public void 沒有補救方法時_建議只講方向不會硬編()
    {
        var bare = EarlyCap with { RemedyWhenTooHigh = null };

        var report = _timeline.Evaluate([bare], PlayerStateBuilder.A().Morality(8), ProgressPosition.Start);

        Assert.That(report.Checkpoints.Single().Advice, Does.Contain("降 3"));
    }

    [Test]
    public void 道德未填時_標為無從判斷()
    {
        var report = _timeline.Evaluate([EarlyCap], PlayerStateBuilder.A(), ProgressPosition.Start);

        var status = report.Checkpoints.Single();
        Assert.Multiple(() =>
        {
            Assert.That(report.CurrentMorality, Is.Null);
            Assert.That(status.Status, Is.EqualTo(RequirementStatus.Unknown));
            Assert.That(status.Direction, Is.EqualTo(MoralityDirection.Unknown));
            Assert.That(status.Advice, Does.Contain("尚未填寫"));
        });
    }

    [Test]
    public void 下一個檢查點_取順序在目前位置之後的第一個()
    {
        var report = _timeline.Evaluate(Both, PlayerStateBuilder.A().Morality(5), new ProgressPosition(300, "江東"));

        Assert.That(report.Next?.Checkpoint.Id, Is.EqualTo("late"));
    }

    [Test]
    public void 下一個檢查點_還沒開始玩時是第一個()
    {
        var report = _timeline.Evaluate(Both, PlayerStateBuilder.A().Morality(5), ProgressPosition.Start);

        Assert.That(report.Next?.Checkpoint.Id, Is.EqualTo("early"));
    }

    [Test]
    public void 下一個檢查點_全部走完後為null()
    {
        var report = _timeline.Evaluate(Both, PlayerStateBuilder.A().Morality(25), new ProgressPosition(1000, "終局"));

        Assert.That(report.Next, Is.Null);
    }

    [Test]
    public void 檢查點依順序排列()
    {
        var report = _timeline.Evaluate([LateTarget, EarlyCap], PlayerStateBuilder.A().Morality(5), ProgressPosition.Start);

        Assert.That(report.Checkpoints.Select(c => c.Checkpoint.Id), Is.EqualTo(new[] { "early", "late" }));
    }

    [Test]
    public void 檢查點寫成別的屬性時丟例外_這是資料檔寫錯()
    {
        var wrong = EarlyCap with { Target = "悟性≤5" };

        Assert.That(
            () => _timeline.Evaluate([wrong], PlayerStateBuilder.A().Morality(3), ProgressPosition.Start),
            Throws.InstanceOf<InvalidOperationException>());
    }

    [Test]
    public void 沒有檢查點時不會爆()
    {
        var report = _timeline.Evaluate([], PlayerStateBuilder.A().Morality(3), ProgressPosition.Start);

        Assert.Multiple(() =>
        {
            Assert.That(report.Checkpoints, Is.Empty);
            Assert.That(report.Next, Is.Null);
            Assert.That(report.CurrentMorality, Is.EqualTo(3));
        });
    }
}
