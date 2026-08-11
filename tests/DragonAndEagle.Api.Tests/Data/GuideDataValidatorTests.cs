using DragonAndEagle.Api.Data;
using DragonAndEagle.Api.Models;
using DragonAndEagle.Api.Rules;

namespace DragonAndEagle.Api.Tests.Data;

[TestFixture]
public class GuideDataValidatorTests
{
    private static MoralityCheckpoint Checkpoint(string id, string target) =>
        new() { Id = id, Label = "測試檢查點", Order = 10, Target = target };

    private static GuideDataset DatasetOf(params GuideEvent[] events) => new(events, []);

    private static GuideDataset DatasetOf(params MoralityCheckpoint[] checkpoints) => new([], checkpoints);

    [Test]
    public void 正常的資料沒有問題()
    {
        var dataset = new GuideDataset(
            [GuideEventBuilder.An("a01-01").At(10), GuideEventBuilder.An("a01-02").At(20)],
            [Checkpoint("m01", "道德≤5")]);

        Assert.That(GuideDataValidator.Validate(dataset), Is.Empty);
    }

    [Test]
    public void 事件_id_重複時會被抓出來()
    {
        var dataset = DatasetOf(
            GuideEventBuilder.An("a01-01").At(10),
            GuideEventBuilder.An("a01-01").At(20));

        Assert.That(GuideDataValidator.Validate(dataset), Has.One.Contains("a01-01").And.One.Contains("重複"));
    }

    [Test]
    public void 順序撞號時會被抓出來()
    {
        var dataset = DatasetOf(
            GuideEventBuilder.An("a01-01").At(10),
            GuideEventBuilder.An("a01-02").At(10));

        var problems = GuideDataValidator.Validate(dataset);

        Assert.That(problems, Has.One.Contains("順序 10").And.One.Contains("a01-01").And.One.Contains("a01-02"));
    }

    [Test]
    public void 看不懂的條件字串會被抓出來()
    {
        var dataset = DatasetOf(GuideEventBuilder.An("a01-01").At(10).Requiring("輕功很高"));

        Assert.That(GuideDataValidator.Validate(dataset), Has.One.Contains("輕功很高"));
    }

    [Test]
    public void 合法的條件字串不會被誤報()
    {
        var dataset = DatasetOf(GuideEventBuilder.An("a01-01").At(10).Requiring("輕功≥30", "道德≤5"));

        Assert.That(GuideDataValidator.Validate(dataset), Is.Empty);
    }

    [Test]
    public void 一個事件有兩個推薦選項時會被抓出來()
    {
        var dataset = DatasetOf(new GuideEvent
        {
            Id = "a01-01",
            Title = "測試事件",
            Order = 10,
            Choices =
            [
                new GuideChoice { Text = "甲", Recommended = true },
                new GuideChoice { Text = "乙", Recommended = true },
            ],
        });

        Assert.That(GuideDataValidator.Validate(dataset), Has.One.Contains("推薦選項"));
    }

    [Test]
    public void 道德檢查點寫成別的屬性時會被抓出來()
    {
        // 悟性≤5 是合法的條件字串，但道德時間軸只拿玩家的道德去比，這樣寫等於永遠不會成立
        var dataset = DatasetOf(Checkpoint("m01", "悟性≤5"));

        Assert.That(GuideDataValidator.Validate(dataset), Has.One.Contains("悟性≤5"));
    }

    [Test]
    public void 道德檢查點語法錯誤時只報一次()
    {
        var dataset = DatasetOf(Checkpoint("m01", "道德要低"));

        Assert.That(GuideDataValidator.Validate(dataset), Has.Exactly(1).Contains("道德要低"));
    }

    [Test]
    public void 圖片不存在時會被抓出來()
    {
        var root = Directory.CreateTempSubdirectory().FullName;
        try
        {
            var dataset = DatasetOf(new GuideEvent
            {
                Id = "a01-01",
                Title = "測試事件",
                Order = 10,
                Images = ["img/01/沒這張.jpg"],
            });

            Assert.That(GuideDataValidator.Validate(dataset, root), Has.One.Contains("沒這張.jpg"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Test]
    public void 圖片存在時不會被誤報()
    {
        var root = Directory.CreateTempSubdirectory().FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(root, "img", "01"));
            File.WriteAllText(Path.Combine(root, "img", "01", "001.jpg"), "");

            var dataset = DatasetOf(new GuideEvent
            {
                Id = "a01-01",
                Title = "測試事件",
                Order = 10,
                Images = ["img/01/001.jpg"],
            });

            Assert.That(GuideDataValidator.Validate(dataset, root), Is.Empty);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Test]
    public void 沒給圖片根目錄時不檢查圖片()
    {
        var dataset = DatasetOf(new GuideEvent
        {
            Id = "a01-01",
            Title = "測試事件",
            Order = 10,
            Images = ["img/01/沒這張.jpg"],
        });

        Assert.That(GuideDataValidator.Validate(dataset, imageRoot: null), Is.Empty);
    }

    [Test]
    public void EnsureValid_把所有問題一次列在例外訊息裡()
    {
        var dataset = DatasetOf(
            GuideEventBuilder.An("a01-01").At(10).Requiring("看不懂"),
            GuideEventBuilder.An("a01-01").At(20));

        var ex = Assert.Throws<GuideDataException>(() => GuideDataValidator.EnsureValid(dataset));

        Assert.Multiple(() =>
        {
            Assert.That(ex.Problems, Has.Count.EqualTo(2));
            Assert.That(ex.Message, Does.Contain("看不懂").And.Contain("a01-01"));
        });
    }

    [Test]
    public void EnsureValid_資料沒問題時原樣回傳()
    {
        var dataset = DatasetOf(GuideEventBuilder.An("a01-01").At(10));

        Assert.That(GuideDataValidator.EnsureValid(dataset), Is.SameAs(dataset));
    }
}
