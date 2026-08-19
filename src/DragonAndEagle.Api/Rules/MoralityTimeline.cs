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

    /// <summary>走了某個分歧的人適用的另一組目標。空的話所有人都對同一個數字。</summary>
    public IReadOnlyList<MoralityVariant> Variants { get; init; } = [];

    /// <summary>挑出適用於這位玩家的目標；沒有變體命中就是原本那個。</summary>
    public (string Target, string? Reason) TargetFor(IReadOnlySet<string> unlocks) =>
        Variants.FirstOrDefault(v => unlocks.Contains(v.WhenUnlocked)) is { } variant
            ? (variant.Target, variant.Reason ?? Reason)
            : (Target, Reason);
}

/// <summary>
/// 同一個檢查點、換一組目標——給走了不同分歧的玩家。
/// </summary>
/// <remarks>
/// 起因是南婆那題（<c>a11-37</c>）：選俠義 +1，選冷漠換第 14 篇木晚風的告白。整條道德
/// 時間軸是照俠義推的，走告白的人一路少 1，後面三個檢查點會全部誤報成「你漏拿了」。
/// <para>
/// 沒有改成把門檻整條降 1：那樣走俠義的人漏掉一個 +1 也不會被抓出來，等於為了照顧
/// 另一條線把檢查點鈍化。兩條各自對各自的數字，兩邊的診斷力都留著。
/// </para>
/// </remarks>
public sealed record MoralityVariant
{
    /// <summary>玩家的 <c>unlocks</c> 裡有這一項時，這組目標才適用。</summary>
    public required string WhenUnlocked { get; init; }

    public required string Target { get; init; }

    /// <summary>沒寫就沿用檢查點原本的說明。</summary>
    public string? Reason { get; init; }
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
            .Select(c => Assess(c, morality, state.Unlocks))
            .ToList();

        var next = statuses.FirstOrDefault(s => s.Checkpoint.Order > position.Order);

        return new MoralityReport(morality, statuses, next);
    }

    private static MoralityCheckpointStatus Assess(
        MoralityCheckpoint original,
        int? morality,
        IReadOnlySet<string> unlocks)
    {
        // 命中變體時把目標與說明換掉再往下走，前端拿到的就是這位玩家該對的那個數字，
        // 不必自己再挑一次。其餘欄位（remedy、label、order）兩條線共用。
        var (targetText, reason) = original.TargetFor(unlocks);
        // Variants 清空：這位玩家該對的數字已經挑好了，把另一條線的目標一起送過去只會讓人分心
        var checkpoint = original with { Target = targetText, Reason = reason, Variants = [] };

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
