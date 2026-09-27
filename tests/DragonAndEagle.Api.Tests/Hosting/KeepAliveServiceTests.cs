using System.Net;
using DragonAndEagle.Api.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace DragonAndEagle.Api.Tests.Hosting;

/// <summary>
/// 保持清醒的那一次自我呼叫：網址組得對、送得出去、失敗了不把站拖下水。
/// </summary>
/// <remarks>
/// 計時器不測，等 15 分鐘沒有意義。要守的是例外那條線：背景服務丟出例外，主機會把整個
/// 程式停掉，所以除了關機以外一律要吞下來；關機時的取消則要放行，否則停站還得等這一次
/// 請求做完。
/// </remarks>
[TestFixture]
public class KeepAliveServiceTests
{
    private const string Host = "dae-walkthrough.azurewebsites.net";
    private const string Url = $"https://{Host}/api/health";

    private static IConfiguration ConfigurationWith(string hostname) => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?> { ["WEBSITE_HOSTNAME"] = hostname })
        .Build();

    private static KeepAliveService ServiceWith(StubHandler handler) => new(
        new StubHttpClientFactory(handler),
        ConfigurationWith(Host),
        NullLogger<KeepAliveService>.Instance);

    [Test]
    public void 不在_App_Service_上就沒有網址()
    {
        // 本機與 WebApplicationFactory 的測試都是這個狀態：根本沒有這個變數
        var configuration = new ConfigurationBuilder().Build();

        Assert.That(KeepAliveService.HealthUrl(configuration), Is.Null);
    }

    [Test]
    public void 在_App_Service_上打預設網域的健康檢查()
    {
        Assert.That(KeepAliveService.HealthUrl(ConfigurationWith(Host)), Is.EqualTo(Url));
    }

    [Test]
    public async Task 送出的是那個網址的_GET()
    {
        var handler = new StubHandler();

        await ServiceWith(handler).PingAsync(Url, CancellationToken.None);

        Assert.That(handler.Requests, Is.EqualTo(new[] { $"GET {Url}" }));
    }

    [Test]
    public async Task 連不上也不往外丟()
    {
        var service = ServiceWith(new StubHandler(new HttpRequestException("連不上")));

        await Assert.ThatAsync(() => service.PingAsync(Url, CancellationToken.None), Throws.Nothing);
    }

    [Test]
    public async Task 逾時也不往外丟()
    {
        // HttpClient 逾時丟的是 TaskCanceledException，跟關機時的取消同一個型別，只差在 token 沒被取消
        var service = ServiceWith(new StubHandler(new TaskCanceledException("逾時", new TimeoutException())));

        await Assert.ThatAsync(() => service.PingAsync(Url, CancellationToken.None), Throws.Nothing);
    }

    [Test]
    public async Task 關機時的取消照樣往外丟()
    {
        var service = ServiceWith(new StubHandler());

        await Assert.ThatAsync(
            () => service.PingAsync(Url, new CancellationToken(canceled: true)),
            Throws.InstanceOf<OperationCanceledException>());
    }

    /// <summary>記下收到的請求；給了例外就丟那個例外，沒給就回 200。</summary>
    private sealed class StubHandler(Exception? failure = null) : HttpMessageHandler
    {
        public List<string> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            // 真的連線也是先看 token：關機時根本不會送出去，直接丟出取消
            cancellationToken.ThrowIfCancellationRequested();

            Requests.Add($"{request.Method} {request.RequestUri}");

            return failure is null
                ? Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK))
                : Task.FromException<HttpResponseMessage>(failure);
        }
    }

    /// <summary>服務每打一次就 using 掉拿到的 client，所以 handler 不能跟著被 dispose。</summary>
    private sealed class StubHttpClientFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }
}
