using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Unicode;
using DragonAndEagle.Api.Contracts;
using DragonAndEagle.Api.Data;
using DragonAndEagle.Api.Hosting;
using DragonAndEagle.Api.Models;
using DragonAndEagle.Api.Rules;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();

builder.Services.ConfigureHttpJsonOptions(options =>
{
    // 列舉走字串：前端拿到 "NewGamePlusOnly" 才看得懂，拿到 0 還要自己對表
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());

    // 預設的編碼器會把中文寫成 \uXXXX，一個字三 bytes 變六 bytes——整份攻略幾乎都是中文，
    // /api/plan 的回應會因此膨脹一倍以上。這個編碼器讓中文直接以 UTF-8 輸出，但仍然轉義
    // < > & 那幾個字元，所以安全性沒有放寬。
    options.SerializerOptions.Encoder = JavaScriptEncoder.Create(UnicodeRanges.All);
});

// 攻略資料是一大包中文 JSON，行動網路上差很多。圖片本來就壓過了，預設的 MIME 清單
// 不含它們，剛好是要的。這站沒有登入、沒有 cookie、回應內容也不隨使用者變化，
// 所以 HTTPS 下開壓縮沒有 BREACH 那類的疑慮。
builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
    options.Providers.Add<BrotliCompressionProvider>();
    options.Providers.Add<GzipCompressionProvider>();
});

// 兩者的預設都是 Optimal，brotli 的 Optimal 是等級 11——慢得離譜，而免費方案每天只有
// 60 分鐘 CPU 配額。Fastest 的壓縮率對這種重複性很高的 JSON 幾乎一樣好。
builder.Services.Configure<BrotliCompressionProviderOptions>(o => o.Level = CompressionLevel.Fastest);
builder.Services.Configure<GzipCompressionProviderOptions>(o => o.Level = CompressionLevel.Fastest);

builder.Services.AddSingleton(sp =>
{
    var env = sp.GetRequiredService<IWebHostEnvironment>();
    return new GuideDataLoader().Load(
        Path.Combine(env.ContentRootPath, "Data"),
        // wwwroot 沒建起來時 WebRootPath 會是 null，那就跳過圖片檢查而不是整個爆掉
        env.WebRootPath);
});

// 原文是連結進來的，專案目錄底下沒有，所以從輸出目錄讀（見 csproj 的說明）
builder.Services.AddSingleton(_ =>
    ArticleLibrary.LoadFrom(Path.Combine(AppContext.BaseDirectory, "Articles")));

builder.Services.AddSingleton<PlaythroughFilter>();
builder.Services.AddSingleton<RouteFilter>();
builder.Services.AddSingleton<MissableDetector>();
builder.Services.AddSingleton<MoralityTimeline>();
builder.Services.AddSingleton<RequirementEvaluator>();
builder.Services.AddSingleton<DeferralRule>();
builder.Services.AddSingleton<LoadoutAdvisor>();
builder.Services.AddSingleton<GuideSearch>();

// F1 沒有 Always On，閒置 20 分鐘就被卸載。程式每 15 分鐘從公開網址打自己的 /api/health，
// 讓平台一直看到有流量——細節與限制見 KeepAliveService。
builder.Services.AddHealthChecks();
builder.Services.AddHttpClient();
builder.Services.AddHostedService<KeepAliveService>();

var app = builder.Build();

// 攻略資料壞掉要在這裡就炸，不要等到第一個玩家送請求進來才發現
var dataset = app.Services.GetRequiredService<GuideDataset>();
_ = app.Services.GetRequiredService<ArticleLibrary>();

// /api/plan 只回 id，內容改由這兩包供應。它們整個部署期間不變，所以 ETag 在這裡算一次
// 就好——之後每次請求只是拿現成的字串比對。
var jsonOptions = app.Services
    .GetRequiredService<IOptions<Microsoft.AspNetCore.Http.Json.JsonOptions>>()
    .Value.SerializerOptions;

var loadoutEntries = dataset.Loadout
    .Select(item =>
    {
        // 驗證器保證 fromEvent 指得到真的事件，所以這裡不必再處理找不到
        var source = dataset.FindEvent(item.FromEvent)!;
        return new LoadoutEntry(item, source.Title, source.Article);
    })
    .ToList();

// 圖鑑上「攻略推薦」那個標，就是「這部有沒有被配裝表收進去」
var loadoutIds = dataset.Loadout.Select(i => i.Id).ToHashSet();

var wuxueRows = dataset.Wuxue
    .Select(entry =>
    {
        // 【條件】混了「劍法≥160」與「特性·佛家根基」兩種寫法。在這裡分一次，前端就不必
        // 再寫一份剖析器，也不會把沒有數值的前提誤當成「你還學不起來」。
        List<Requirement> stats = [];
        List<string> notes = [];

        foreach (var text in entry.Requires)
        {
            if (Requirement.TryParse(text, out var parsed)) stats.Add(parsed);
            else notes.Add(text);
        }

        return new WuxueRow(entry, stats, notes, loadoutIds.Contains(entry.Id));
    })
    .ToList();

// 隊友的入隊與推薦都是事件 id，在這裡換成標題與篇號，前端才不必為了一百名隊友抓整包事件
var catalog = new CompanionCatalog(dataset);
var companionRows = dataset.Companions
    .Select(c => new CompanionRow(c, catalog.JoinsOf(c), catalog.SourceOf(c)))
    .ToList();

// 搜尋回的配裝、武學與隊友要跟 /api/loadout、/api/wuxue、/api/companions 長得一模一樣
// （前端拿同一個型別去讀），所以共用上面那幾份，不另外投影一次
var loadoutById = loadoutEntries.ToDictionary(e => e.Item.Id);
var wuxueById = wuxueRows.ToDictionary(r => r.Entry.Id);
var companionById = companionRows.ToDictionary(r => r.Entry.Id);

var eventsETag = ETagOf(dataset.InOrder, jsonOptions);
var loadoutETag = ETagOf(loadoutEntries, jsonOptions);
var wuxueETag = ETagOf(wuxueRows, jsonOptions);
var companionsETag = ETagOf(companionRows, jsonOptions);

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

// 正式站在 App Service 的反向代理後面，TLS 是那一層終止的，這裡看到的通訊協定會是 http。
// 應用程式設定 ASPNETCORE_FORWARDEDHEADERS_ENABLED=true 讓 X-Forwarded-Proto 被讀進來，
// 否則下面這行會把已經是 https 的請求一轉再轉。
app.UseHttpsRedirection();

app.UseResponseCompression();
app.UseDefaultFiles();
app.UseStaticFiles(new StaticFileOptions { OnPrepareResponse = CacheStaticFile });

app.MapGet("/api/events", (HttpRequest request) => Cacheable(request, eventsETag, dataset.InOrder))
    .WithName("GetEvents");

app.MapGet("/api/events/{id}", (string id, GuideDataset data) =>
        data.FindEvent(id) is { } found ? Results.Ok(found) : Results.NotFound())
    .WithName("GetEvent");

app.MapGet("/api/morality", (GuideDataset data) => data.MoralityCheckpoints)
    .WithName("GetMoralityCheckpoints");

// 存檔設定的路線與出身選項。前端本來是從計畫裡的事件反推，那樣路線專屬的事件一旦全部
// 完成，選項就會從表單上消失——玩家反而在最需要的時候看不到自己走的是哪條線。
app.MapGet("/api/vocabulary", (GuideDataset data) => data.Vocabulary)
    .WithName("GetVocabulary");

// 配裝表不吃存檔，所以是 GET 而不是像 /api/plan 那樣 POST 進度。/loadout 頁與 /plan 的
// 配裝區塊都吃這包。
app.MapGet("/api/loadout", (HttpRequest request) => Cacheable(request, loadoutETag, loadoutEntries))
    .WithName("GetLoadout");

// 武學圖鑑：375 部全列，含遊戲裡拿不到的那 26 部。整包約 300 KB，但一份不會變的靜態資料
// 走 ETag 只要抓一次，之後都是 304——分頁反而讓前端的篩選與排序得跟後端來回。
app.MapGet("/api/wuxue", (HttpRequest request) => Cacheable(request, wuxueETag, wuxueRows))
    .WithName("GetWuxue");

// 隊友名冊：100 名全列，含招不到與圖鑑外的。「已招募」吃的是玩家存檔，所以不在這裡算——
// 這包跟 /api/wuxue 一樣是不吃存檔的靜態資料，只附上前端判斷時要用的事件與分歧資訊。
app.MapGet("/api/companions", (HttpRequest request) => Cacheable(request, companionsETag, companionRows))
    .WithName("GetCompanions");

// 全站搜尋。q 空白時回空結果而不是 400——前端輸入框一清空就是這個狀態，那不是錯誤。
app.MapGet("/api/search", (string? q, GuideSearch search) =>
{
    var results = search.Search(q);

    return new SearchResponse(
        Query: q?.Trim() ?? "",
        Articles: results.Articles,
        Loadout: [.. results.Loadout.Select(i => loadoutById[i.Id])],
        Wuxue: [.. results.Wuxue.Select(w => wuxueById[w.Id])],
        Companions: [.. results.Companions.Select(c => companionById[c.Id])]);
})
    .WithName("Search");

app.MapGet("/api/articles", (ArticleLibrary articles) => articles.Summaries)
    .WithName("GetArticles");

app.MapGet("/api/articles/{number:int}", (int number, ArticleLibrary articles) =>
        articles.Find(number) is { } found ? Results.Ok(found) : Results.NotFound())
    .WithName("GetArticle");

app.MapPost("/api/plan", (
    PlayerStateRequest request,
    GuideDataset data,
    PlaythroughFilter playthrough,
    RouteFilter routes,
    MissableDetector missables,
    MoralityTimeline morality,
    RequirementEvaluator requirements,
    DeferralRule deferral,
    LoadoutAdvisor loadout) =>
{
    var state = request.ToPlayerState();

    // 兩層過濾疊起來：周目與出身先擋掉這周目根本拿不到的，再依已選路線擋掉走不到的
    var byPlaythrough = playthrough.Apply(data.InOrder, state);
    var byRoute = routes.Apply(byPlaythrough.Available, state);

    var position = missables.Locate(byRoute.Available, state);

    var planned = byRoute.Available
        .Where(e => !state.CompletedEventIds.Contains(e.Id))
        .Select(e =>
        {
            var outcome = requirements.Evaluate(e.Requires, state);
            return new PlannedEventRef(e.Id, outcome, deferral.Place(e, outcome, position));
        })
        .ToList();

    // 分兩袋而不是讓前端自己看 placement 篩：兩邊的排序與呈現差很多，前端拿到的形狀
    // 就該是它要畫的形狀。placement 留著是為了畫「可以回頭做了」那個標記。
    static bool IsDeferred(PlannedEventRef p) => p.Placement
        is PlanPlacement.WaitingOnRequirement
        or PlanPlacement.Remember;

    var missableReport = missables.Detect(byRoute.Available, state);

    return new PlanResponse(
        Position: position,
        Upcoming: [.. planned.Where(p => !IsDeferred(p))],
        Deferred: [.. planned.Where(IsDeferred)],
        Excluded:
        [
            .. byPlaythrough.Excluded
                .Concat(byRoute.Excluded)
                .Select(x => new ExcludedEventRef(x.Event.Id, x.Reason, x.Message)),
        ],
        Missables: new MissableRefs(
            [.. missableReport.Overdue.Select(e => e.Id)],
            [.. missableReport.PendingInRegion.Select(e => e.Id)]),
        Morality: morality.Evaluate(data.MoralityCheckpoints, state, position),
        Loadout:
        [
            .. loadout.Advise(data.Loadout, byRoute.Available, state, position)
                .Select(a => new LoadoutAdviceRef(
                    a.Item.Id, a.Source.Id, a.Requirements, a.Obtained)),
        ]);
})
    .WithName("GetPlan");

// 保持清醒的自我呼叫與部署後 CI 的叫醒都打這裡。沒有登記任何檢查項目，所以只回 Healthy，
// 不碰攻略資料、不用登入。資料在開頭取 GuideDataset 時就驗過了，驗不過的那一版走不到
// app.Run()，這裡也就不會回 200。
app.MapHealthChecks("/api/health");

// 前端是 SPA：直接開 /articles/1 或在那頁按重新整理時，後端沒有這條路由，
// 要把 index.html 送回去讓 vue-router 自己接手。
//
// 它必須是唯一一個不快取的東西：裡面寫著這一版 /assets 的檔名，被快取住的話，補完新
// 文章重新部署之後，回頭的人會拿到舊 index.html 指向已經不存在的 js。
app.MapFallbackToFile("index.html", new StaticFileOptions
{
    OnPrepareResponse = context => context.Context.Response.Headers.CacheControl = "no-cache",
});

// 但 /api 底下不能落到上面那行，不然打錯的路徑會拿到一頁 HTML 而不是 404
app.MapFallback("/api/{*rest}", () => Results.NotFound());

app.Run();

/// <summary>
/// 內容從序列化後的位元組雜湊出一個 ETag。
/// </summary>
/// <remarks>
/// 用內容而不是版號或啟動時間：資料沒改的部署（只改前端、只改樣式）不該讓所有人重抓
/// 這兩包。取前 16 個十六進位字元就夠——這是快取比對，不是簽章。
/// </remarks>
static string ETagOf(object payload, JsonSerializerOptions options) =>
    $"\"{Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(payload, options)))[..16]}\"";

/// <summary>
/// 內容不變的那幾包共用的回應方式：帶 ETag，對得上就回 304。
/// </summary>
/// <remarks>
/// 不用 <c>max-age</c> 而用 <c>no-cache</c>：檔名裡沒有內容雜湊（不像 /assets），部署新的
/// 一篇之後不能讓人拿著舊的不放。<c>no-cache</c> 是「每次都問一次」，不是「不要快取」——
/// 命中時回的 304 只有幾十 bytes。
/// </remarks>
static IResult Cacheable(HttpRequest request, string etag, object payload)
{
    var response = request.HttpContext.Response;
    response.Headers.ETag = etag;
    response.Headers.CacheControl = "no-cache";

    return request.Headers.IfNoneMatch.Contains(etag)
        ? Results.StatusCode(StatusCodes.Status304NotModified)
        : Results.Ok(payload);
}

// 靜態檔案的快取原則。
//
// 圖片佔了整站 85 MB 裡的絕大部分，預設只有 ETag——每張圖每次都還是要來問一次，
// 一篇原文最多 68 張，手機上光是問就要等。兩種檔案的條件不一樣，所以分開處理。
static void CacheStaticFile(StaticFileResponseContext context)
{
    var path = context.Context.Request.Path;

    var cacheControl = path switch
    {
        // vite 產的檔名帶內容雜湊，內容改了檔名就會改，可以讓瀏覽器永遠不用再問
        _ when path.StartsWithSegments("/assets") => "public,max-age=31536000,immutable",

        // 截圖的檔名是固定編號（img/01/001.jpg），哪天重抓原文有可能同名不同內容，
        // 所以只給一週而不是永久
        _ when path.StartsWithSegments("/img") => "public,max-age=604800",

        _ => null,
    };

    if (cacheControl is not null)
    {
        context.Context.Response.Headers.CacheControl = cacheControl;
    }
}

/// <summary>讓測試專案能用 <c>WebApplicationFactory</c> 把整個站叫起來。</summary>
public partial class Program;
