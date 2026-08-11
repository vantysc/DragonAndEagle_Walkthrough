using DragonAndEagle.Api.Models;

namespace DragonAndEagle.Api.Rules;

public enum RequirementStatus
{
    /// <summary>已達成。</summary>
    Met,

    /// <summary>沒達成，且知道差多少。</summary>
    Unmet,

    /// <summary>玩家還沒填這個屬性，無從判斷。</summary>
    Unknown,
}

/// <summary>單一條件的判定結果，附上可直接顯示的說明。</summary>
public sealed record RequirementCheck(
    Requirement Requirement,
    RequirementStatus Status,
    int? Actual,
    int Gap,
    string Message);

/// <summary>一組條件的整體判定結果。</summary>
public sealed record RequirementOutcome(IReadOnlyList<RequirementCheck> Checks)
{
    /// <summary>全部條件都達成才算數；有任何一項無從判斷時不算達成。</summary>
    public bool IsMet => Checks.All(c => c.Status == RequirementStatus.Met);

    /// <summary>擋住這件事的條件，供前端列出「還差什麼」。</summary>
    public IReadOnlyList<RequirementCheck> Blocking =>
        [.. Checks.Where(c => c.Status != RequirementStatus.Met)];
}

/// <summary>
/// 把攻略寫的條件字串拿去比對玩家目前數值。
/// </summary>
public sealed class RequirementEvaluator
{
    public RequirementOutcome Evaluate(IEnumerable<string> requirements, PlayerState state)
        => new([.. requirements.Select(text => Check(Requirement.Parse(text), state))]);

    private static RequirementCheck Check(Requirement requirement, PlayerState state)
    {
        var actual = state.StatOrNull(requirement.Stat);

        if (actual is null)
        {
            return new RequirementCheck(
                requirement,
                RequirementStatus.Unknown,
                Actual: null,
                Gap: 0,
                Message: $"需要 {requirement}，但尚未填寫「{requirement.Stat}」");
        }

        if (requirement.IsSatisfiedBy(actual.Value))
        {
            return new RequirementCheck(
                requirement,
                RequirementStatus.Met,
                actual,
                Gap: 0,
                Message: $"{requirement}（目前 {actual}）");
        }

        var gap = requirement.GapFrom(actual.Value);
        var direction = requirement.IsExceededBy(actual.Value) ? "超出" : "差";

        return new RequirementCheck(
            requirement,
            RequirementStatus.Unmet,
            actual,
            gap,
            Message: $"需要 {requirement}，目前 {actual}（{direction} {gap}）");
    }
}
