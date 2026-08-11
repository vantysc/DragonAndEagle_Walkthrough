using DragonAndEagle.Api.Models;

namespace DragonAndEagle.Api.Tests;

/// <summary>
/// 測試用的 <see cref="PlayerState"/> 建構器。
/// 每個測試只關心一兩個屬性，其餘留白——「留白」本身就是要測的情境之一。
/// </summary>
internal sealed class PlayerStateBuilder
{
    private readonly Dictionary<string, int> _stats = [];
    private readonly HashSet<string> _routes = [];
    private readonly HashSet<string> _completed = [];
    private int _playthrough = 1;
    private string? _origin;

    public static PlayerStateBuilder A() => new();

    public PlayerStateBuilder With(string stat, int value)
    {
        _stats[stat] = value;
        return this;
    }

    public PlayerStateBuilder Morality(int value) => With(StatNames.Morality, value);

    public PlayerStateBuilder Comprehension(int value) => With(StatNames.Comprehension, value);

    public PlayerStateBuilder Level(int value) => With(StatNames.Level, value);

    public PlayerStateBuilder OnPlaythrough(int n)
    {
        _playthrough = n;
        return this;
    }

    public PlayerStateBuilder FromOrigin(string origin)
    {
        _origin = origin;
        return this;
    }

    public PlayerStateBuilder OnRoute(params string[] routes)
    {
        foreach (var r in routes) _routes.Add(r);
        return this;
    }

    public PlayerStateBuilder HavingDone(params string[] eventIds)
    {
        foreach (var id in eventIds) _completed.Add(id);
        return this;
    }

    public PlayerState Build() => new()
    {
        Playthrough = _playthrough,
        Origin = _origin,
        Routes = _routes,
        Stats = _stats,
        CompletedEventIds = _completed,
    };

    public static implicit operator PlayerState(PlayerStateBuilder b) => b.Build();
}
