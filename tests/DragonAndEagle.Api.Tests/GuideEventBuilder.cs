using DragonAndEagle.Api.Models;

namespace DragonAndEagle.Api.Tests;

/// <summary>測試用的 <see cref="GuideEvent"/> 建構器。</summary>
internal sealed class GuideEventBuilder
{
    private string _id = "test-1";
    private string _title = "測試事件";
    private string _region = "荊襄";
    private string _location = "襄陽城";
    private int _order;
    private bool _missable;
    private bool _newGamePlus;
    private string? _originExclusive;
    private int? _moralityAfter;
    private List<string> _requires = [];
    private List<string> _routes = [];
    private List<GuideChoice> _choices = [];

    public static GuideEventBuilder An(string id = "test-1") => new() { _id = id };

    public GuideEventBuilder Titled(string title)
    {
        _title = title;
        return this;
    }

    public GuideEventBuilder In(string region, string? location = null)
    {
        _region = region;
        if (location is not null) _location = location;
        return this;
    }

    public GuideEventBuilder At(int order)
    {
        _order = order;
        return this;
    }

    public GuideEventBuilder Requiring(params string[] requires)
    {
        _requires = [.. requires];
        return this;
    }

    public GuideEventBuilder OnRoute(params string[] routes)
    {
        _routes = [.. routes];
        return this;
    }

    public GuideEventBuilder Choosing(params GuideChoice[] choices)
    {
        _choices = [.. choices];
        return this;
    }

    public GuideEventBuilder ThatIsMissable()
    {
        _missable = true;
        return this;
    }

    public GuideEventBuilder NewGamePlusOnly()
    {
        _newGamePlus = true;
        return this;
    }

    public GuideEventBuilder ExclusiveToOrigin(string origin)
    {
        _originExclusive = origin;
        return this;
    }

    public GuideEventBuilder LeavingMoralityAt(int morality)
    {
        _moralityAfter = morality;
        return this;
    }

    public GuideEvent Build() => new()
    {
        Id = _id,
        Title = _title,
        Region = _region,
        Location = _location,
        Order = _order,
        Requires = _requires,
        Routes = _routes,
        Choices = _choices,
        Missable = _missable,
        RequiresNewGamePlus = _newGamePlus,
        OriginExclusive = _originExclusive,
        MoralityAfter = _moralityAfter,
    };

    public static implicit operator GuideEvent(GuideEventBuilder b) => b.Build();
}
