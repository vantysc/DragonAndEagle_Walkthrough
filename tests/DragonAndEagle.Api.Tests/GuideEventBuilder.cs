using DragonAndEagle.Api.Models;

namespace DragonAndEagle.Api.Tests;

/// <summary>測試用的 <see cref="GuideEvent"/> 建構器。</summary>
internal sealed class GuideEventBuilder
{
    private string _id = "test-1";
    private string _title = "測試事件";
    private string _region = "荊襄";
    private string _location = "襄陽城";

    // 真資料裡 kind 是必填的，這裡給預設值是為了讓不關心分級的測試不必每筆都寫。
    // 挑「取得」當預設是因為它是最不特別的那個：不像 瑣事／回訪 會被收起來，
    // 也不像 決策 會被特別對待，用它當背景值才不會讓別的測試意外測到分級的副作用。
    private EventKind _kind = EventKind.取得;
    private int _article;
    private int _order;
    private bool _missable;
    private bool _newGamePlus;
    private string? _originExclusive;
    private int? _moralityAfter;
    private string? _note;
    private string? _warning;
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

    public GuideEventBuilder FromArticle(int article)
    {
        _article = article;
        return this;
    }

    public GuideEventBuilder OfKind(EventKind kind)
    {
        _kind = kind;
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

    public GuideEventBuilder Noting(string note)
    {
        _note = note;
        return this;
    }

    public GuideEventBuilder Warning(string warning)
    {
        _warning = warning;
        return this;
    }

    public GuideEvent Build() => new()
    {
        Id = _id,
        Title = _title,
        Region = _region,
        Location = _location,
        Kind = _kind,
        Article = _article,
        Order = _order,
        Requires = _requires,
        Routes = _routes,
        Choices = _choices,
        Missable = _missable,
        RequiresNewGamePlus = _newGamePlus,
        OriginExclusive = _originExclusive,
        MoralityAfter = _moralityAfter,
        Note = _note,
        Warning = _warning,
    };

    public static implicit operator GuideEvent(GuideEventBuilder b) => b.Build();
}
