using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using DragonAndEagle.Api.Contracts;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Hosting;

namespace DragonAndEagle.Api.Tests;

/// <summary>
/// <c>/api/search</c> 打在真的語料上。
/// </summary>
/// <remarks>
/// 用真資料而不是造的：搜尋要驗的正是「22 篇原文切得開、搜得到」，換成三行樣本就等於
/// 沒測到那件事。
/// </remarks>
[TestFixture]
public class SearchEndpointTests
{
    private WebApplicationFactory<Program> _factory = null!;

    [OneTimeSetUp]
    public void SetUp() => _factory = new WebApplicationFactory<Program>()
        .WithWebHostBuilder(builder => builder.UseEnvironment(Environments.Development));

    [OneTimeTearDown]
    public void TearDown() => _factory.Dispose();

    // 站上的列舉走字串（見 Program.cs 的 JsonStringEnumConverter），讀回來也要同一套，
    // 否則 kind 的「決策」對不回 EventKind
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private async Task<SearchResponse> Search(string query)
    {
        var response = await _factory.CreateClient()
            .GetAsync($"/api/search?q={Uri.EscapeDataString(query)}");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        return (await response.Content.ReadFromJsonAsync<SearchResponse>(Json))!;
    }

    [Test]
    public async Task 兩種語料都搜得到()
    {
        // 妙手空空是神器，原文與配裝兩邊都有，剛好一次驗完兩袋
        var results = await Search("妙手空空");

        Assert.Multiple(() =>
        {
            Assert.That(results.Query, Is.EqualTo("妙手空空"));
            Assert.That(results.Articles, Is.Not.Empty);
            Assert.That(results.Loadout, Is.Not.Empty);
        });
    }

    [Test]
    public async Task 三袋一次到齊()
    {
        // 細斟北斗劍法原文、配裝、圖鑑三邊都有。同一個名字在三個地方講的是三件事：
        // 原文說它出自哪一段、配裝說該不該帶、圖鑑說幾星與怎麼學——所以不合併成一袋。
        var results = await Search("細斟北斗劍法");

        Assert.Multiple(() =>
        {
            Assert.That(results.Articles, Is.Not.Empty);
            Assert.That(results.Loadout, Is.Not.Empty);
            Assert.That(results.Wuxue, Is.Not.Empty);
            Assert.That(results.Wuxue.Select(w => w.Entry.Id), Does.Contain("細斟北斗劍法"));
        });
    }

    [Test]
    public async Task 只在圖鑑裡的武學也搜得到()
    {
        // 配裝表沒收的那一百多部只有圖鑑找得到。這條要是紅了，等於搜尋還停在只認配裝表，
        // 玩家搜一部沒被推薦的武學會得到「找不到」。
        var results = await Search("太玄劍法");

        Assert.Multiple(() =>
        {
            Assert.That(results.Wuxue.Select(w => w.Entry.Id), Does.Contain("太玄劍法"));
            Assert.That(results.Loadout.Select(e => e.Item.Id), Does.Not.Contain("太玄劍法"));
        });
    }

    [Test]
    public async Task 用特性與獲取處也找得到武學()
    {
        // 玩家記得的常常不是招式名，而是「那個七星劍意」或「東海無名島」。
        // 【範圍】刻意沒進比對——「3格內單體攻擊」幾百部都一樣，搜「3格」會回半份圖鑑。
        var byTrait = await Search("七星劍意");
        var byRange = await Search("3格內單體攻擊");

        Assert.Multiple(() =>
        {
            Assert.That(byTrait.Wuxue, Is.Not.Empty);
            Assert.That(byRange.Wuxue, Is.Empty, "【範圍】不該進搜尋，不然一搜就是半份圖鑑");
        });
    }

    [Test]
    public async Task 原文命中依篇號由前往後排()
    {
        // 排序就是遊戲的時間順序——第 3 篇的線索排在第 12 篇前面才幫得上忙
        var articles = (await Search("道德")).Articles.Select(a => a.Article).ToList();

        Assert.That(articles, Is.Ordered);
        Assert.That(articles, Is.Not.Empty);
    }

    [Test]
    public async Task 命中的段落不是整篇()
    {
        // 切不開的話會回一整篇兩萬字。段落是「一段一件事」，長度該是幾十字的量級。
        var hit = (await Search("妙手空空")).Articles.First();

        Assert.That(hit.Text, Has.Length.LessThan(600));
    }

    [Test]
    public async Task 沒打字回空結果而不是_400()
    {
        var response = await _factory.CreateClient().GetAsync("/api/search");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        var results = (await response.Content.ReadFromJsonAsync<SearchResponse>(Json))!;

        Assert.Multiple(() =>
        {
            Assert.That(results.Query, Is.Empty);
            Assert.That(results.Articles, Is.Empty);
            Assert.That(results.Loadout, Is.Empty);
            Assert.That(results.Wuxue, Is.Empty, "空字串會命中整份圖鑑，回整包沒有意義");
        });
    }

    [Test]
    public async Task 搜不到的字回空的三袋_不是錯誤()
    {
        var results = await Search("這個字串全站都不會有ZZZ");

        Assert.Multiple(() =>
        {
            Assert.That(results.Articles, Is.Empty);
            Assert.That(results.Loadout, Is.Empty);
            Assert.That(results.Wuxue, Is.Empty);
        });
    }

    [Test]
    public async Task 配裝命中帶得出取得處的篇號()
    {
        // 前端要拿它連回原文那一篇，跟 /api/loadout 是同一個形狀
        var entry = (await Search("妙手空空")).Loadout.First();

        Assert.Multiple(() =>
        {
            Assert.That(entry.SourceArticle, Is.GreaterThan(0));
            Assert.That(entry.SourceTitle, Is.Not.Empty);
        });
    }
}
