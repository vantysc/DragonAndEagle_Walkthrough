using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace DragonAndEagle.Api.Models;

public enum RequirementOperator
{
    AtLeast,
    AtMost,
    GreaterThan,
    LessThan,
    EqualTo,
}

/// <summary>
/// 單一條件，例如「輕功≥30」「悟性≤5」「道德=25」。
/// </summary>
/// <remarks>
/// 攻略資料裡以字串書寫（<c>"requires": ["輕功≥30", "悟性≤5"]</c>）而不是巢狀物件，
/// 因為 22 篇的條件要靠人工從原文謄寫，字串跟原文的寫法一模一樣，抄錯的機會最低。
/// </remarks>
public sealed partial record Requirement(string Stat, RequirementOperator Operator, int Value)
{
    // 屬性名稱吃掉所有非比較符號、非空白的字元；>= 必須排在 > 前面，否則 "≥" 會被拆成 ">" 加殘字
    [GeneratedRegex(@"^\s*(?<stat>[^\s<>=≥≤]+)\s*(?<op>>=|<=|==|≥|≤|>|<|=)\s*(?<value>-?\d+)\s*$")]
    private static partial Regex Syntax { get; }

    public static Requirement Parse(string text)
        => TryParse(text, out var requirement)
            ? requirement
            : throw new FormatException($"無法解析條件「{text}」，格式應為「屬性≥數值」，例如「輕功≥30」。");

    public static bool TryParse(string? text, [NotNullWhen(true)] out Requirement? requirement)
    {
        requirement = null;
        if (string.IsNullOrWhiteSpace(text)) return false;

        var m = Syntax.Match(text);
        if (!m.Success) return false;

        if (!int.TryParse(m.Groups["value"].ValueSpan, out var value)) return false;

        var op = m.Groups["op"].Value switch
        {
            ">=" or "≥" => RequirementOperator.AtLeast,
            "<=" or "≤" => RequirementOperator.AtMost,
            ">" => RequirementOperator.GreaterThan,
            "<" => RequirementOperator.LessThan,
            _ => RequirementOperator.EqualTo,
        };

        requirement = new Requirement(m.Groups["stat"].Value, op, value);
        return true;
    }

    /// <summary>目前數值是否滿足本條件。</summary>
    public bool IsSatisfiedBy(int actual) => Operator switch
    {
        RequirementOperator.AtLeast => actual >= Value,
        RequirementOperator.AtMost => actual <= Value,
        RequirementOperator.GreaterThan => actual > Value,
        RequirementOperator.LessThan => actual < Value,
        _ => actual == Value,
    };

    /// <summary>要滿足本條件還差多少（已滿足時為 0）。</summary>
    public int GapFrom(int actual) => Operator switch
    {
        RequirementOperator.AtLeast => Math.Max(0, Value - actual),
        RequirementOperator.AtMost => Math.Max(0, actual - Value),
        // 嚴格不等式的門檻在 Value±1，所以剛好等於 Value 時仍差 1 點
        RequirementOperator.GreaterThan => Math.Max(0, Value + 1 - actual),
        RequirementOperator.LessThan => Math.Max(0, actual - (Value - 1)),
        _ => Math.Abs(actual - Value),
    };

    /// <summary>目前數值是否已超過上限（相對於還沒練到下限）。用來決定訊息要說「差」還是「超出」。</summary>
    public bool IsExceededBy(int actual) => Operator switch
    {
        RequirementOperator.AtMost or RequirementOperator.LessThan => true,
        RequirementOperator.EqualTo => actual > Value,
        _ => false,
    };

    public override string ToString() => $"{Stat}{Symbol}{Value}";

    private string Symbol => Operator switch
    {
        RequirementOperator.AtLeast => "≥",
        RequirementOperator.AtMost => "≤",
        RequirementOperator.GreaterThan => ">",
        RequirementOperator.LessThan => "<",
        _ => "=",
    };
}
