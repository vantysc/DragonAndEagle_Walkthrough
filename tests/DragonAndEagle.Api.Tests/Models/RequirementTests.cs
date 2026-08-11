using DragonAndEagle.Api.Models;

namespace DragonAndEagle.Api.Tests.Models;

[TestFixture]
public class RequirementParseTests
{
    // 全形 ≥ ≤ 是從攻略原文直接謄過來的寫法，ASCII 版是手打時比較順的寫法，兩者都要吃
    [TestCase("輕功≥30", "輕功", RequirementOperator.AtLeast, 30)]
    [TestCase("輕功>=30", "輕功", RequirementOperator.AtLeast, 30)]
    [TestCase("悟性≤5", "悟性", RequirementOperator.AtMost, 5)]
    [TestCase("悟性<=5", "悟性", RequirementOperator.AtMost, 5)]
    [TestCase("道德>5", "道德", RequirementOperator.GreaterThan, 5)]
    [TestCase("道德<5", "道德", RequirementOperator.LessThan, 5)]
    [TestCase("道德=25", "道德", RequirementOperator.EqualTo, 25)]
    [TestCase("道德==25", "道德", RequirementOperator.EqualTo, 25)]
    [TestCase("劍法≥140", "劍法", RequirementOperator.AtLeast, 140)]
    [TestCase("等級≥80", "等級", RequirementOperator.AtLeast, 80)]
    public void Parse_接受攻略原文寫法(string text, string stat, RequirementOperator op, int value)
    {
        var requirement = Requirement.Parse(text);

        Assert.Multiple(() =>
        {
            Assert.That(requirement.Stat, Is.EqualTo(stat));
            Assert.That(requirement.Operator, Is.EqualTo(op));
            Assert.That(requirement.Value, Is.EqualTo(value));
        });
    }

    [TestCase("  輕功 ≥ 30  ")]
    [TestCase("輕功≥ 30")]
    public void Parse_忽略空白(string text)
    {
        Assert.That(Requirement.Parse(text), Is.EqualTo(new Requirement("輕功", RequirementOperator.AtLeast, 30)));
    }

    [Test]
    public void Parse_接受負數_因為道德會掉到負的()
    {
        Assert.That(Requirement.Parse("道德≤-3"), Is.EqualTo(new Requirement("道德", RequirementOperator.AtMost, -3)));
    }

    [TestCase("")]
    [TestCase("   ")]
    [TestCase("輕功")]
    [TestCase("≥30")]
    [TestCase("輕功≥")]
    [TestCase("輕功≥三十")]
    [TestCase("輕功~30")]
    public void Parse_格式不對就丟例外_讓資料檔的筆誤在載入時就爆出來(string text)
    {
        Assert.That(() => Requirement.Parse(text), Throws.InstanceOf<FormatException>());
    }

    [Test]
    public void TryParse_格式不對時回傳false且不丟例外()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Requirement.TryParse("輕功~30", out var bad), Is.False);
            Assert.That(bad, Is.Null);
            Assert.That(Requirement.TryParse(null, out var none), Is.False);
            Assert.That(none, Is.Null);
        });
    }

    [Test]
    public void TryParse_格式正確時回傳true並給出結果()
    {
        Assert.That(Requirement.TryParse("輕功≥30", out var requirement), Is.True);
        Assert.That(requirement, Is.EqualTo(new Requirement("輕功", RequirementOperator.AtLeast, 30)));
    }

    [TestCase("輕功≥30")]
    [TestCase("悟性≤5")]
    [TestCase("道德>5")]
    [TestCase("道德<5")]
    [TestCase("道德=25")]
    public void ToString_輸出全形符號_直接給前端顯示(string canonical)
    {
        Assert.That(Requirement.Parse(canonical).ToString(), Is.EqualTo(canonical));
    }

    [TestCase("輕功>=30", "輕功≥30")]
    [TestCase("悟性<=5", "悟性≤5")]
    [TestCase("道德==25", "道德=25")]
    public void ToString_把ASCII寫法正規化(string ascii, string expected)
    {
        Assert.That(Requirement.Parse(ascii).ToString(), Is.EqualTo(expected));
    }
}

[TestFixture]
public class RequirementSatisfactionTests
{
    // 邊界值：攻略常寫「≥30」而玩家剛好 30，這種情形必須算過關
    [TestCase("輕功≥30", 29, false)]
    [TestCase("輕功≥30", 30, true)]
    [TestCase("輕功≥30", 31, true)]
    [TestCase("悟性≤5", 4, true)]
    [TestCase("悟性≤5", 5, true)]
    [TestCase("悟性≤5", 6, false)]
    [TestCase("道德>5", 5, false)]
    [TestCase("道德>5", 6, true)]
    [TestCase("道德<5", 4, true)]
    [TestCase("道德<5", 5, false)]
    [TestCase("道德=25", 24, false)]
    [TestCase("道德=25", 25, true)]
    [TestCase("道德=25", 26, false)]
    public void IsSatisfiedBy_邊界值(string text, int actual, bool expected)
    {
        Assert.That(Requirement.Parse(text).IsSatisfiedBy(actual), Is.EqualTo(expected));
    }

    [TestCase("輕功≥30", 20, 10)]
    [TestCase("輕功≥30", 30, 0)]
    [TestCase("輕功≥30", 45, 0)]
    [TestCase("劍法≥140", 100, 40)]
    [TestCase("悟性≤5", 7, 2)]
    [TestCase("悟性≤5", 5, 0)]
    [TestCase("道德>5", 5, 1)]      // 要「大於 5」，5 還差 1 點
    [TestCase("道德<5", 5, 1)]      // 要「小於 5」，5 也差 1 點
    [TestCase("道德=25", 20, 5)]
    [TestCase("道德=25", 30, 5)]
    [TestCase("道德=25", 25, 0)]
    public void GapFrom_算出還差幾點(string text, int actual, int expectedGap)
    {
        Assert.That(Requirement.Parse(text).GapFrom(actual), Is.EqualTo(expectedGap));
    }
}
