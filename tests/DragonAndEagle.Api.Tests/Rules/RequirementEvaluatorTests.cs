using DragonAndEagle.Api.Rules;

namespace DragonAndEagle.Api.Tests.Rules;

[TestFixture]
public class RequirementEvaluatorTests
{
    private RequirementEvaluator _evaluator = null!;

    [SetUp]
    public void SetUp() => _evaluator = new RequirementEvaluator();

    [Test]
    public void 沒有任何條件時視為可做()
    {
        var outcome = _evaluator.Evaluate([], PlayerStateBuilder.A());

        Assert.Multiple(() =>
        {
            Assert.That(outcome.IsMet, Is.True);
            Assert.That(outcome.Checks, Is.Empty);
            Assert.That(outcome.Blocking, Is.Empty);
        });
    }

    [Test]
    public void 屬性門檻_達標()
    {
        var outcome = _evaluator.Evaluate(["輕功≥30"], PlayerStateBuilder.A().With("輕功", 45));

        Assert.Multiple(() =>
        {
            Assert.That(outcome.IsMet, Is.True);
            Assert.That(outcome.Checks.Single().Status, Is.EqualTo(RequirementStatus.Met));
            Assert.That(outcome.Checks.Single().Actual, Is.EqualTo(45));
            Assert.That(outcome.Checks.Single().Gap, Is.Zero);
        });
    }

    [Test]
    public void 屬性門檻_剛好等於邊界值算達標()
    {
        var outcome = _evaluator.Evaluate(["輕功≥30"], PlayerStateBuilder.A().With("輕功", 30));

        Assert.That(outcome.IsMet, Is.True);
    }

    // 計畫的端到端案例 1：輕功 20 時，破廟古劍應列在「條件不足」並標示差 10 點
    [Test]
    public void 屬性門檻_不足時說明還差幾點()
    {
        var outcome = _evaluator.Evaluate(["輕功≥30"], PlayerStateBuilder.A().With("輕功", 20));

        var check = outcome.Checks.Single();
        Assert.Multiple(() =>
        {
            Assert.That(outcome.IsMet, Is.False);
            Assert.That(check.Status, Is.EqualTo(RequirementStatus.Unmet));
            Assert.That(check.Actual, Is.EqualTo(20));
            Assert.That(check.Gap, Is.EqualTo(10));
            Assert.That(check.Message, Does.Contain("輕功≥30").And.Contain("20").And.Contain("10"));
        });
    }

    [Test]
    public void 武學門檻_劍法140()
    {
        var state = PlayerStateBuilder.A().With("劍法", 100);

        var outcome = _evaluator.Evaluate(["劍法≥140"], state);

        Assert.Multiple(() =>
        {
            Assert.That(outcome.IsMet, Is.False);
            Assert.That(outcome.Checks.Single().Gap, Is.EqualTo(40));
        });
    }

    [TestCase(4, true)]
    [TestCase(5, true)]
    [TestCase(6, false)]
    public void 道德上限_前期要壓在5以下(int morality, bool expected)
    {
        var outcome = _evaluator.Evaluate(["道德≤5"], PlayerStateBuilder.A().Morality(morality));

        Assert.That(outcome.IsMet, Is.EqualTo(expected));
    }

    [TestCase(5, false)]
    [TestCase(6, true)]
    public void 道德下限_某些事件要求道德大於5(int morality, bool expected)
    {
        var outcome = _evaluator.Evaluate(["道德>5"], PlayerStateBuilder.A().Morality(morality));

        Assert.That(outcome.IsMet, Is.EqualTo(expected));
    }

    [TestCase(24, false)]
    [TestCase(25, true)]
    [TestCase(26, false)]
    public void 道德定值_後期衡山派要求剛好25(int morality, bool expected)
    {
        var outcome = _evaluator.Evaluate(["道德=25"], PlayerStateBuilder.A().Morality(morality));

        Assert.That(outcome.IsMet, Is.EqualTo(expected));
    }

    [Test]
    public void 悟性上限_超標時訊息說超出而不是差()
    {
        var outcome = _evaluator.Evaluate(["悟性≤5"], PlayerStateBuilder.A().Comprehension(7));

        var check = outcome.Checks.Single();
        Assert.Multiple(() =>
        {
            Assert.That(check.Status, Is.EqualTo(RequirementStatus.Unmet));
            Assert.That(check.Gap, Is.EqualTo(2));
            Assert.That(check.Message, Does.Contain("超出"));
            Assert.That(check.Message, Does.Not.Contain("差"));
        });
    }

    [Test]
    public void 悟性下限_不足時訊息說差()
    {
        var outcome = _evaluator.Evaluate(["悟性≥8"], PlayerStateBuilder.A().Comprehension(3));

        Assert.That(outcome.Checks.Single().Message, Does.Contain("差").And.Not.Contain("超出"));
    }

    [Test]
    public void 多條件並存_全部達成才算可做()
    {
        var state = PlayerStateBuilder.A().With("輕功", 40).Morality(3).Comprehension(4);

        var outcome = _evaluator.Evaluate(["輕功≥30", "道德≤5", "悟性≤5"], state);

        Assert.Multiple(() =>
        {
            Assert.That(outcome.IsMet, Is.True);
            Assert.That(outcome.Checks, Has.Count.EqualTo(3));
            Assert.That(outcome.Blocking, Is.Empty);
        });
    }

    [Test]
    public void 多條件並存_只列出擋住的那幾項()
    {
        var state = PlayerStateBuilder.A().With("輕功", 20).Morality(3).Comprehension(9);

        var outcome = _evaluator.Evaluate(["輕功≥30", "道德≤5", "悟性≤5"], state);

        Assert.Multiple(() =>
        {
            Assert.That(outcome.IsMet, Is.False);
            Assert.That(outcome.Checks, Has.Count.EqualTo(3));
            Assert.That(outcome.Blocking.Select(c => c.Requirement.Stat), Is.EquivalentTo(new[] { "輕功", "悟性" }));
        });
    }

    // 玩家是邊玩邊補數值的，沒填的屬性不能當 0——否則「悟性≤5」會被誤判成已達成
    [Test]
    public void 屬性沒填時標為無從判斷而不是達成()
    {
        var outcome = _evaluator.Evaluate(["悟性≤5"], PlayerStateBuilder.A());

        var check = outcome.Checks.Single();
        Assert.Multiple(() =>
        {
            Assert.That(outcome.IsMet, Is.False);
            Assert.That(check.Status, Is.EqualTo(RequirementStatus.Unknown));
            Assert.That(check.Actual, Is.Null);
            Assert.That(check.Message, Does.Contain("尚未填寫").And.Contain("悟性"));
        });
    }

    [Test]
    public void 屬性沒填時也不會被誤判成不足()
    {
        var outcome = _evaluator.Evaluate(["輕功≥30"], PlayerStateBuilder.A());

        Assert.That(outcome.Checks.Single().Status, Is.EqualTo(RequirementStatus.Unknown));
    }

    [Test]
    public void 條件字串格式錯誤時丟例外_讓資料檔筆誤在測試就爆掉()
    {
        Assert.That(
            () => _evaluator.Evaluate(["輕功很高"], PlayerStateBuilder.A()),
            Throws.InstanceOf<FormatException>());
    }

    [Test]
    public void 判定結果保留原始條件順序_前端才能照攻略的寫法呈現()
    {
        var state = PlayerStateBuilder.A().With("輕功", 40).Morality(3);

        var outcome = _evaluator.Evaluate(["道德≤5", "輕功≥30"], state);

        Assert.That(outcome.Checks.Select(c => c.Requirement.Stat), Is.EqualTo(new[] { "道德", "輕功" }));
    }
}
