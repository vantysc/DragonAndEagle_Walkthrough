namespace DragonAndEagle.Api.Hosting;

/// <summary>
/// App Service F1 沒有 Always On，閒置 20 分鐘就會被卸載，下一個請求得等冷啟動。
/// 這裡定期打自己的公開網址，請求會從平台前端繞一圈再進來，算是有流量。
/// </summary>
/// <remarks>
/// 只能讓醒著的行程不睡著：部署、平台回收或配額停機之後，行程連同計時器都不在了，
/// 要等下一個請求才會再啟動。部署後由 CI 叫醒；其餘情況就是下一個開站的人——頁面與 API
/// 由同一個 App Service 送出，開頁本身就是那個請求。
/// </remarks>
public sealed class KeepAliveService(
    IHttpClientFactory httpClientFactory,
    IConfiguration configuration,
    ILogger<KeepAliveService> logger) : BackgroundService
{
    // PeriodicTimer 第一次觸發也在建立後滿一個間隔，所以啟動 15 分鐘後才打第一次。
    // 刻意寫死而不是做成設定：只要超過 20 分鐘的閒置門檻，這整套就白做了。
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(15);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var url = HealthUrl(configuration);
        if (url is null)
        {
            return; // 本機與測試不在 App Service 上，不用保持清醒
        }

        using var timer = new PeriodicTimer(Interval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await PingAsync(url, stoppingToken);
        }
    }

    /// <summary>App Service 會自動設定 WEBSITE_HOSTNAME（預設網域）；沒有就代表不在 App Service 上。</summary>
    internal static string? HealthUrl(IConfiguration configuration)
    {
        var host = configuration["WEBSITE_HOSTNAME"];
        return string.IsNullOrWhiteSpace(host) ? null : $"https://{host}/api/health";
    }

    internal async Task PingAsync(string url, CancellationToken ct)
    {
        try
        {
            using var client = httpClientFactory.CreateClient(nameof(KeepAliveService));
            using var response = await client.GetAsync(url, ct);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("保持清醒：自我呼叫回應 {Status}", (int)response.StatusCode);
            }
        }
        // 背景服務丟出例外會讓整個程式停掉，所以除了關機以外一律吞下。
        // HttpClient 逾時丟的也是 TaskCanceledException，只能靠 token 分辨是不是在關機。
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "保持清醒：自我呼叫失敗");
        }
    }
}
