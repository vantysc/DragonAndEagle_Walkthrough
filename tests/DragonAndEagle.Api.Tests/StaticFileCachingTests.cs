using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Hosting;

namespace DragonAndEagle.Api.Tests;

/// <summary>
/// 靜態檔案的快取標頭。
/// </summary>
/// <remarks>
/// 這幾條規則錯了不會有任何人看到例外：只會變成「手機上每張截圖每次都重問一遍」或
/// 「補完新文章之後回頭的人卡在舊的 index.html」——兩種都是靜靜地壞掉，所以要測。
/// </remarks>
[TestFixture]
public class StaticFileCachingTests
{
    private WebApplicationFactory<Program> _factory = null!;

    [OneTimeSetUp]
    public void SetUp() => _factory = new WebApplicationFactory<Program>()
        .WithWebHostBuilder(builder => builder.UseEnvironment(Environments.Development));

    [OneTimeTearDown]
    public void TearDown() => _factory.Dispose();

    [Test]
    public async Task 截圖帶得出快取期限()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/img/01/001.jpg");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(response.Headers.CacheControl?.ToString(), Does.Contain("max-age=604800"));
    }

    [Test]
    public async Task 首頁不快取_否則重新部署後會抓到不存在的_js()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/plan");

        // wwwroot/index.html 是 vite 的產物、不進版控，沒建過前端就跳過而不是紅一片
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            Assert.Ignore("wwwroot/index.html 還沒建出來，先跑 npm run build");
        }

        Assert.That(response.Headers.CacheControl?.NoCache, Is.True);
    }

    [Test]
    public async Task 打錯的_api_路徑回_404_而不是一頁_html()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/api/nope");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        Assert.That(response.Content.Headers.ContentType?.MediaType, Is.Not.EqualTo("text/html"));
    }
}
