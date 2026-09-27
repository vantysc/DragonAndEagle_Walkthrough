using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Hosting;

namespace DragonAndEagle.Api.Tests;

/// <summary>
/// <c>/api/health</c>：保持清醒的自我呼叫與部署後 CI 的叫醒都打這裡。
/// </summary>
/// <remarks>
/// 它壞了不會有人看到例外：被 /api 的 fallback 吃成 404，或哪天加了登入要求，CI 那步會紅，
/// 但站上的計時器只會每 15 分鐘默默記一筆警告，站照樣睡著。
/// </remarks>
[TestFixture]
public class HealthEndpointTests
{
    private WebApplicationFactory<Program> _factory = null!;

    [OneTimeSetUp]
    public void SetUp() => _factory = new WebApplicationFactory<Program>()
        .WithWebHostBuilder(builder => builder.UseEnvironment(Environments.Development));

    [OneTimeTearDown]
    public void TearDown() => _factory.Dispose();

    [Test]
    public async Task 不帶任何憑證就回_200()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/api/health");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }
}
