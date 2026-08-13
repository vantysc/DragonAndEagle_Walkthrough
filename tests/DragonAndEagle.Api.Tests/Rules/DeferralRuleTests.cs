using DragonAndEagle.Api.Models;
using DragonAndEagle.Api.Rules;

namespace DragonAndEagle.Api.Tests.Rules;

[TestFixture]
public class DeferralRuleTests
{
    private DeferralRule _rule = null!;
    private RequirementEvaluator _requirements = null!;

    [SetUp]
    public void SetUp()
    {
        _rule = new DeferralRule();
        _requirements = new RequirementEvaluator();
    }

    /// <summary>照 <c>/api/plan</c> 的實際用法接線：條件先算，再拿去分段。</summary>
    private PlanPlacement Place(GuideEvent e, PlayerState state, int positionOrder = 0) =>
        _rule.Place(
            e,
            _requirements.Evaluate(e.Requires, state),
            new ProgressPosition(positionOrder, "荊襄"));

    [Test]
    public void 沒有條件的一般事件直接進待辦()
    {
        var e = GuideEventBuilder.An("a01-10").At(100).Build();

        Assert.That(Place(e, PlayerStateBuilder.A()), Is.EqualTo(PlanPlacement.Todo));
    }

    [Test]
    public void 條件還沒到的事件不佔待辦的位置()
    {
        var e = GuideEventBuilder.An("a01-01").At(100).Requiring("輕功≥30").Build();
        var state = PlayerStateBuilder.A().With("輕功", 12);

        Assert.That(Place(e, state), Is.EqualTo(PlanPlacement.WaitingOnRequirement));
    }

    [Test]
    public void 屬性還沒填時也先押後_不要拿沒把握的事塞待辦()
    {
        var e = GuideEventBuilder.An("a01-01").At(100).Requiring("輕功≥30").Build();

        Assert.That(Place(e, PlayerStateBuilder.A()), Is.EqualTo(PlanPlacement.WaitingOnRequirement));
    }

    [Test]
    public void 條件到了而且早就走過頭_標成回頭補()
    {
        // 這條是整個 phase 的重點：玩家不必記得「輕功練到 80 要回破廟」，站幫他記
        var e = GuideEventBuilder.An("a01-01").At(100).Requiring("輕功≥30").Build();
        var state = PlayerStateBuilder.A().With("輕功", 90);

        Assert.That(Place(e, state, positionOrder: 500), Is.EqualTo(PlanPlacement.Revisit));
    }

    [Test]
    public void 條件到了但還沒走到那裡_就只是普通待辦()
    {
        var e = GuideEventBuilder.An("a01-01").At(100).Requiring("輕功≥30").Build();
        var state = PlayerStateBuilder.A().With("輕功", 90);

        Assert.That(Place(e, state, positionOrder: 50), Is.EqualTo(PlanPlacement.Todo));
    }

    [Test]
    public void 回訪事件掛在備忘裡_不會卡在待辦最前面()
    {
        var e = GuideEventBuilder.An("a02-11").At(100).OfKind(EventKind.回訪).Build();

        Assert.That(Place(e, PlayerStateBuilder.A(), positionOrder: 500), Is.EqualTo(PlanPlacement.Remember));
    }

    [Test]
    public void 錯過就沒了的事件_條件不夠也照樣顯示()
    {
        // 條件不夠是「現在拿不到」，錯過是「以後永遠拿不到」，後者不能被前者蓋掉
        var e = GuideEventBuilder.An("a01-30").At(100)
            .Requiring("道德≤5")
            .ThatIsMissable()
            .Build();
        var state = PlayerStateBuilder.A().Morality(9);

        Assert.That(Place(e, state), Is.EqualTo(PlanPlacement.Todo));
    }

    [Test]
    public void 錯過就沒了的回訪事件也照樣顯示()
    {
        var e = GuideEventBuilder.An("a04-34").At(100).OfKind(EventKind.回訪).ThatIsMissable().Build();

        Assert.That(Place(e, PlayerStateBuilder.A()), Is.EqualTo(PlanPlacement.Todo));
    }

    [TestCase(EventKind.瑣事)]
    [TestCase(EventKind.開局)]
    public void 瑣事與開局照樣是待辦_收不收是前端的事(EventKind kind)
    {
        // 後端偷藏的話，API 就再也答不出「這個地圖總共有幾件事」
        var e = GuideEventBuilder.An("a02-02").At(100).OfKind(kind).Build();

        Assert.That(Place(e, PlayerStateBuilder.A()), Is.EqualTo(PlanPlacement.Todo));
    }
}
