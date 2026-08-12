using System.Text.Json.Serialization;
using DragonAndEagle.Api.Contracts;
using DragonAndEagle.Api.Data;
using DragonAndEagle.Api.Rules;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();

// 列舉走字串：前端拿到 "NewGamePlusOnly" 才看得懂，拿到 0 還要自己對表
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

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

var app = builder.Build();

// 攻略資料壞掉要在這裡就炸，不要等到第一個玩家送請求進來才發現
_ = app.Services.GetRequiredService<GuideDataset>();
_ = app.Services.GetRequiredService<ArticleLibrary>();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();
app.UseDefaultFiles();
app.UseStaticFiles();

app.MapGet("/api/events", (GuideDataset data) => data.InOrder)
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
    RequirementEvaluator requirements) =>
{
    var state = request.ToPlayerState();

    // 兩層過濾疊起來：周目與出身先擋掉這周目根本拿不到的，再依已選路線擋掉走不到的
    var byPlaythrough = playthrough.Apply(data.InOrder, state);
    var byRoute = routes.Apply(byPlaythrough.Available, state);

    var position = missables.Locate(byRoute.Available, state);

    var upcoming = byRoute.Available
        .Where(e => !state.CompletedEventIds.Contains(e.Id))
        .Select(e => new PlannedEvent(e, requirements.Evaluate(e.Requires, state)))
        .ToList();

    return new PlanResponse(
        Position: position,
        Upcoming: upcoming,
        Excluded: [.. byPlaythrough.Excluded, .. byRoute.Excluded],
        Missables: missables.Detect(byRoute.Available, state),
        Morality: morality.Evaluate(data.MoralityCheckpoints, state, position));
})
    .WithName("GetPlan");

// 前端是 SPA：直接開 /articles/1 或在那頁按重新整理時，後端沒有這條路由，
// 要把 index.html 送回去讓 vue-router 自己接手。
app.MapFallbackToFile("index.html");

// 但 /api 底下不能落到上面那行，不然打錯的路徑會拿到一頁 HTML 而不是 404
app.MapFallback("/api/{*rest}", () => Results.NotFound());

app.Run();

/// <summary>讓測試專案能用 <c>WebApplicationFactory</c> 把整個站叫起來。</summary>
public partial class Program;
