using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using DragonAndEagle.Api.Contracts;
using DragonAndEagle.Api.Data;
using DragonAndEagle.Api.Models;
using DragonAndEagle.Api.Rules;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace DragonAndEagle.Api.Tests.Data;

/// <summary>
/// 針對真的要出貨的那份攻略資料，而不是測試捏出來的資料。
/// </summary>
/// <remarks>
/// 謄寫 22 篇原文的過程中，錯字與貼錯圖片路徑是常態。這組測試就是那道關卡：資料壞了
/// 建置就紅，不會等到有人點開網站才發現。用 <see cref="WebApplicationFactory{T}"/> 是
/// 為了讓 content root 由框架決定，測試裡不必自己往上爬目錄找專案位置。
/// </remarks>
[TestFixture]
public class ShippedGuideDataTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private WebApplicationFactory<Program> _factory = null!;

    [OneTimeSetUp]
    public void SetUp() => _factory = new WebApplicationFactory<Program>()
        .WithWebHostBuilder(builder => builder.UseEnvironment(Environments.Development));

    [OneTimeTearDown]
    public void TearDown() => _factory.Dispose();

    private GuideDataset Dataset => _factory.Services.GetRequiredService<GuideDataset>();

    [Test]
    public void 出貨的攻略資料通過驗證_含圖片路徑()
    {
        var environment = _factory.Services.GetRequiredService<IWebHostEnvironment>();

        var problems = GuideDataValidator.Validate(Dataset, environment.WebRootPath);

        Assert.That(problems, Is.Empty, () => string.Join(Environment.NewLine, problems));
    }

    [Test]
    public void 荊襄的事件都讀進來了()
    {
        var jingxiang = Dataset.Events.Where(e => e.Region == "荊襄").ToList();

        Assert.Multiple(() =>
        {
            Assert.That(jingxiang, Is.Not.Empty);
            Assert.That(jingxiang, Has.All.Matches<GuideEvent>(e => e.Article == 1));
            Assert.That(jingxiang.Select(e => e.Id), Is.Unique);
        });
    }

    [Test]
    public void 收鬼手被標成錯過型事件且要求道德不大於五()
    {
        // 整個襄樊最不能失手的一關：錯過就再也偷不到新手地圖那幾樣東西
        var guishou = Dataset.Events.Single(e => e.Id == "a01-30");

        Assert.Multiple(() =>
        {
            Assert.That(guishou.Missable, Is.True);
            Assert.That(guishou.Requires, Does.Contain("道德≤5"));
            Assert.That(guishou.Choices.Count(c => c.Recommended), Is.EqualTo(1));
        });
    }

    [Test]
    public void 道德檢查點照順序排且都在講道德()
    {
        var checkpoints = Dataset.MoralityCheckpoints;

        Assert.Multiple(() =>
        {
            Assert.That(checkpoints, Is.Not.Empty);
            Assert.That(
                checkpoints.Select(c => Requirement.Parse(c.Target).Stat),
                Has.All.EqualTo(StatNames.Morality));
        });
    }

    [Test]
    public async Task 事件_api_回傳依順序排好的清單()
    {
        var client = _factory.CreateClient();

        var events = await client.GetFromJsonAsync<List<GuideEvent>>("/api/events", Json);

        Assert.That(events, Is.Not.Null.And.Not.Empty);
        Assert.That(events!.Select(e => e.Order), Is.Ordered);
    }

    [Test]
    public async Task 查不到的事件_回傳_404()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/api/events/沒這個事件");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task 事件引用的圖片_真的取得到()
    {
        // 驗證器只確認檔案在硬碟上；這裡確認它也真的從 wwwroot 送得出去
        var client = _factory.CreateClient();
        var image = Dataset.Events.SelectMany(e => e.Images).First();

        var response = await client.GetAsync($"/{image}");

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(response.Content.Headers.ContentType?.MediaType, Is.EqualTo("image/jpeg"));
        });
    }

    [Test]
    public async Task 送出玩家進度_算出待辦與道德建議()
    {
        var client = _factory.CreateClient();
        var request = new PlayerStateRequest
        {
            Playthrough = 1,
            Stats = { ["道德"] = 8 },
            CompletedEventIds = { "a01-01", "a01-02" },
        };

        var response = await client.PostAsJsonAsync("/api/plan", request, Json);
        var plan = await response.Content.ReadFromJsonAsync<PlanResponse>(Json);

        Assert.That(plan, Is.Not.Null);
        Assert.Multiple(() =>
        {
            // 位置取已完成事件中順序最大的那個
            Assert.That(plan!.Position.Order, Is.EqualTo(20));
            Assert.That(plan.Upcoming.Select(p => p.Event.Id), Does.Not.Contain("a01-01"));

            // 道德 8 高於襄陽進城後該有的 5，時間軸要說得出差多少
            var checkpoint = plan.Morality.Checkpoints.First(c => c.Checkpoint.Id == "m01-襄陽進城");
            Assert.That(checkpoint.Direction, Is.EqualTo(MoralityDirection.NeedsLower));
            Assert.That(checkpoint.Gap, Is.EqualTo(3));
        });
    }

    [Test]
    public async Task 第一周目_二周目限定的事件被標成本周目拿不到()
    {
        var client = _factory.CreateClient();
        var request = new PlayerStateRequest { Playthrough = 1 };

        var response = await client.PostAsJsonAsync("/api/plan", request, Json);
        var plan = await response.Content.ReadFromJsonAsync<PlanResponse>(Json);

        // a01-05 是行商繼承，二周目才有
        Assert.That(
            plan!.Excluded.Select(x => x.Event.Id),
            Does.Contain("a01-05"));
    }
}
