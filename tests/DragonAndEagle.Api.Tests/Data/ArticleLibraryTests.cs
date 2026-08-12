using DragonAndEagle.Api.Data;

namespace DragonAndEagle.Api.Tests.Data;

[TestFixture]
public class ArticleLibraryTests
{
    private const string Sample = """
        ---
        article: 1
        title: 極限收集攻略1 荊襄地區全劇情
        source: zhihu
        sourceUrl: https://zhuanlan.zhihu.com/p/3074159915
        bilibiliUrl: https://www.bilibili.com/opus/992082890737057800
        images: 68
        ---

        上來先過劇情

        ![Image 1](img/01/001.jpg)
        """;

    [Test]
    public void 讀得出標題與來源連結()
    {
        var article = ArticleLibrary.Parse(1, Sample);

        Assert.Multiple(() =>
        {
            Assert.That(article.Number, Is.EqualTo(1));
            Assert.That(article.Title, Is.EqualTo("極限收集攻略1 荊襄地區全劇情"));
            Assert.That(article.SourceUrl, Is.EqualTo("https://zhuanlan.zhihu.com/p/3074159915"));
            Assert.That(article.BilibiliUrl, Is.EqualTo("https://www.bilibili.com/opus/992082890737057800"));
            Assert.That(article.ImageCount, Is.EqualTo(68));
        });
    }

    [Test]
    public void 正文不含_frontmatter()
    {
        var article = ArticleLibrary.Parse(1, Sample);

        Assert.Multiple(() =>
        {
            Assert.That(article.Body, Does.StartWith("上來先過劇情"));
            Assert.That(article.Body, Does.Not.Contain("sourceUrl"));
            Assert.That(article.Body, Does.Contain("![Image 1](img/01/001.jpg)"));
        });
    }

    [Test]
    public void 網址裡的冒號不會被切斷()
    {
        // 「: 」只切第一個，不然 https:// 會把值切成 https
        var article = ArticleLibrary.Parse(1, Sample);

        Assert.That(article.SourceUrl, Does.StartWith("https://"));
    }

    [Test]
    public void CRLF_的檔案也讀得出來()
    {
        // git 的 autocrlf 會在簽出時換行，重新 clone 出來的檔案是 CRLF
        var article = ArticleLibrary.Parse(1, Sample.ReplaceLineEndings("\r\n"));

        Assert.Multiple(() =>
        {
            Assert.That(article.Title, Is.EqualTo("極限收集攻略1 荊襄地區全劇情"));
            Assert.That(article.Body, Does.StartWith("上來先過劇情"));
        });
    }

    [Test]
    public void 沒有_frontmatter_時退回用篇號當標題()
    {
        var article = ArticleLibrary.Parse(7, "就只是一段正文");

        Assert.Multiple(() =>
        {
            Assert.That(article.Title, Is.EqualTo("第 7 篇"));
            Assert.That(article.Body, Is.EqualTo("就只是一段正文"));
            Assert.That(article.SourceUrl, Is.Null);
        });
    }

    [Test]
    public void 找不到目錄時說得出要跑哪個指令()
    {
        var missing = Path.Combine(Path.GetTempPath(), $"沒這個目錄-{Guid.NewGuid():N}");

        var ex = Assert.Throws<DirectoryNotFoundException>(() => ArticleLibrary.LoadFrom(missing));

        Assert.That(ex.Message, Does.Contain("npm run pipeline"));
    }
}
