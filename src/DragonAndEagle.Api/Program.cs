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

builder.Services.AddSingleton<PlaythroughFilter>();
builder.Services.AddSingleton<RouteFilter>();
builder.Services.AddSingleton<MissableDetector>();
builder.Services.AddSingleton<MoralityTimeline>();
builder.Services.AddSingleton<RequirementEvaluator>();

var app = builder.Build();

// 攻略資料壞掉要在這裡就炸，不要等到第一個玩家送請求進來才發現
_ = app.Services.GetRequiredService<GuideDataset>();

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

app.Run();

/// <summary>讓測試專案能用 <c>WebApplicationFactory</c> 把整個站叫起來。</summary>
public partial class Program;
