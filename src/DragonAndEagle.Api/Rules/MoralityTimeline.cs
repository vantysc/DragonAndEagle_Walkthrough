using DragonAndEagle.Api.Models;

namespace DragonAndEagle.Api.Rules;

/// <summary>
/// 道德時間軸上的一個檢查點。
/// </summary>
/// <remarks>
/// 道德是這款遊戲最容易玩壞的數值：前期要壓在 5 以下才收得到低道德隊友、開得了黑店，
/// 後期又要拉到 25 才拿得到衡山派的獎勵。走過頭再回頭補的成本很高，所以要沿路對照。
/// </remarks>
public sealed record MoralityCheckpoint
{
    public required string Id { get; init; }

    /// <summary>檢查點名稱，例如「荊襄結束前」。</summary>
    public required string Label { get; init; }

    /// <summary>對應到事件的順序，用來判斷哪個檢查點是下一個。</summary>
    public int Order { get; init; }

    /// <summary>目標，以 <see cref="Requirement"/> 的寫法表示，例如 <c>"道德≤5"</c>。</summary>
    public required string Target { get; init; }

    /// <summary>為什麼要壓在這個值。</summary>
    public string? Reason { get; init; }

    /// <summary>攻略提供的降道德方法。</summary>
    public string? RemedyWhenTooHigh { get; init; }

    /// <summary>攻略提供的升道德方法。</summary>
    public string? RemedyWhenTooLow { get; init; }
}

public enum MoralityDirection
{
    OnTarget,
    NeedsLower,
    NeedsHigher,
    Unknown,
}

public sealed record MoralityCheckpointStatus(
    MoralityCheckpoint Checkpoint,
    RequirementStatus Status,
    int? Actual,
    int Gap,
    MoralityDirection Direction,
    string Advice);

public sealed record MoralityReport(
    int? CurrentMorality,
    IReadOnlyList<MoralityCheckpointStatus> Checkpoints,
    MoralityCheckpointStatus? Next);

/// <summary>
/// 拿玩家目前的道德去對照時間軸上的每個檢查點，偏離時給出方向與差距。
/// </summary>
public sealed class MoralityTimeline
{
    public MoralityReport Evaluate(
        IEnumerable<MoralityCheckpoint> checkpoints,
        PlayerState state,
        ProgressPosition position)
    {
        var morality = state.Morality;

        var statuses = checkpoints
            .OrderBy(c => c.Order)
            .Select(c => Assess(c, morality))
            .ToList();

        var next = statuses.FirstOrDefault(s => s.Checkpoint.Order > position.Order);

        return new MoralityReport(morality, statuses, next);
    }

    private static MoralityCheckpointStatus Assess(MoralityCheckpoint checkpoint, int? morality)
    {
        var target = Requirement.Parse(checkpoint.Target);

        if (target.Stat != StatNames.Morality)
        {
            throw new InvalidOperationException(
                $"道德檢查點「{checkpoint.Id}」的目標寫成「{checkpoint.Target}」，" +
                $"但道德時間軸只能針對「{StatNames.Morality}」。");
        }

        if (morality is null)
        {
            return new MoralityCheckpointStatus(
                checkpoint, RequirementStatus.Unknown, null, 0, MoralityDirection.Unknown,
                $"{checkpoint.Label}需要 {target}，但尚未填寫道德");
        }

        var actual = morality.Value;

        if (target.IsSatisfiedBy(actual))
        {
            return new MoralityCheckpointStatus(
                checkpoint, RequirementStatus.Met, actual, 0, MoralityDirection.OnTarget,
                $"道德 {actual}，符合{checkpoint.Label}的 {target}");
        }

        var gap = target.GapFrom(actual);
        var tooHigh = target.IsExceededBy(actual);
        var direction = tooHigh ? MoralityDirection.NeedsLower : MoralityDirection.NeedsHigher;
        var verb = tooHigh ? "降" : "升";
        var remedy = tooHigh ? checkpoint.RemedyWhenTooHigh : checkpoint.RemedyWhenTooLow;

        var advice = $"道德 {actual}，{checkpoint.Label}需要 {target}，要{verb} {gap} 點";
        if (!string.IsNullOrWhiteSpace(remedy)) advice += $"：{remedy}";

        return new MoralityCheckpointStatus(checkpoint, RequirementStatus.Unmet, actual, gap, direction, advice);
    }
}
