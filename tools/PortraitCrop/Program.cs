using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Text.Json;

// 從 TapTap @臨崖攻略組〈隊友篇〉的 15 張長圖裁出隊友立繪，並產生給人眼核對的檢查表。
//
//   dotnet run --project tools/PortraitCrop -- zoom [頁]   名＋詳情欄的原尺寸截圖，謄寫時對照用
//   dotnet run --project tools/PortraitCrop -- grid [頁]   一頁的圖示格原尺寸並排，畫上偵測到的裁切框
//   dotnet run --project tools/PortraitCrop -- crop [頁]   裁圖寫進 wwwroot，再從 wwwroot 讀回來產檢查表
//
// 原圖第一次用到時下載到 source/，產物都寫在 out/，兩者都不進版控。欄、列與立繪卡的範圍都從像素偵測，
// manifest.json 只記原圖在哪、每頁幾名。
// 檢查表刻意讀 wwwroot 裡的成品與 Data/companions 的資料，而不是記憶體裡剛裁好的那張——
// 要核對的是實際出貨的檔案有沒有對到那個人，不是這支程式的中間產物。

var repo = FindRepoRoot();
var tool = Path.Combine(repo, "tools", "PortraitCrop");
var paths = new Paths(
    Source: Path.Combine(tool, "source"),
    Out: Path.Combine(tool, "out"),
    Portraits: Path.Combine(repo, "src", "DragonAndEagle.Api", "wwwroot", "img", "companions"),
    Data: Path.Combine(repo, "src", "DragonAndEagle.Api", "Data", "companions"));
Directory.CreateDirectory(paths.Source);
Directory.CreateDirectory(paths.Out);

var manifest = Manifest.Load(Path.Combine(tool, "manifest.json"));
var command = args.FirstOrDefault() ?? "crop";
int? onlyPage = args.Length > 1 ? int.Parse(args[1]) : null;

using var http = new HttpClient();
http.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64)");

foreach (var page in manifest.Pages)
{
    if (onlyPage is int wanted && page.Page != wanted) continue;

    using var bitmap = new Bitmap(await Sources.Ensure(http, page, paths.Source));
    if (command == "profile")
    {
        Layout.PrintColumnProfile(new Pixels(bitmap));
        continue;
    }

    var layout = Layout.Detect(new Pixels(bitmap), page);
    Console.WriteLine(layout.Describe(page));

    switch (command)
    {
        case "zoom":
            Sheets.Zoom(bitmap, page, layout, paths.Out);
            break;
        case "grid":
            Sheets.Grid(bitmap, page, layout, paths.Out);
            break;
        case "crop":
            Portraits.Write(bitmap, page, layout, paths.Portraits);
            Sheets.Check(bitmap, page, layout, paths);
            break;
        default:
            throw new ArgumentException($"不認得的指令「{command}」：只有 zoom、grid、crop");
    }
}

static string FindRepoRoot()
{
    for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
    {
        if (File.Exists(Path.Combine(dir.FullName, "DragonAndEagle.slnx"))) return dir.FullName;
    }

    throw new InvalidOperationException("往上找不到 DragonAndEagle.slnx，這支工具要在 repo 裡跑");
}

sealed record Paths(string Source, string Out, string Portraits, string Data);

sealed record Manifest(IReadOnlyList<PageSpec> Pages)
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public static Manifest Load(string path) =>
        JsonSerializer.Deserialize<Manifest>(File.ReadAllText(path), Options)
        ?? throw new InvalidDataException($"{path} 是空的");
}

/// <param name="Page">〈隊友篇〉第幾張圖，1–15。</param>
/// <param name="Etag">圖在 TapTap 圖床上的檔名，不含 <c>.png</c>。</param>
/// <param name="Count">這一頁有幾名隊友。</param>
/// <param name="Skip">表頭底下先跳過幾列才是第一名隊友（第 1 頁開頭是一列說明）。</param>
sealed record PageSpec(int Page, string Etag, int Count, int Skip = 0);

static class Sources
{
    private const string Prefix = "https://img2-tc.tapimg.com/moment/etag/";

    public static async Task<string> Ensure(HttpClient http, PageSpec page, string directory)
    {
        var path = Path.Combine(directory, $"{page.Page:00}.png");
        if (File.Exists(path)) return path;

        Console.WriteLine($"下載第 {page.Page} 頁原圖…");
        await File.WriteAllBytesAsync(path, await http.GetByteArrayAsync($"{Prefix}{page.Etag}.png"));
        return path;
    }
}

/// <summary>整張圖的像素一次搬進陣列；逐點 <c>GetPixel</c> 掃一張 2314×4128 的圖要好幾秒。</summary>
sealed class Pixels
{
    private readonly int[] _argb;

    public Pixels(Bitmap bitmap)
    {
        Width = bitmap.Width;
        Height = bitmap.Height;
        _argb = new int[Width * Height];

        var data = bitmap.LockBits(
            new Rectangle(0, 0, Width, Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            Marshal.Copy(data.Scan0, _argb, 0, _argb.Length);
        }
        finally
        {
            bitmap.UnlockBits(data);
        }
    }

    public int Width { get; }

    public int Height { get; }

    /// <summary>表格的框線是深褐色；淡藍的水印與米色底都不會被當成線。</summary>
    public bool Dark(int x, int y) => Luminance(x, y) < 110_000;

    /// <summary>
    /// 格線跟立繪卡之間的白底。水印的淡藍筆畫蓋在白底上也還是亮的，要算進來——
    /// 只認純白的話，第 5、6 列那幾條被水印大圓弧劃過的縫會被當成卡。
    /// </summary>
    public bool Light(int x, int y) => Luminance(x, y) >= 150_000;

    private int Luminance(int x, int y)
    {
        var p = _argb[y * Width + x];
        return ((p >> 16) & 0xFF) * 299 + ((p >> 8) & 0xFF) * 587 + (p & 0xFF) * 114;
    }
}

readonly record struct Span(int Start, int End)
{
    public int Length => End - Start + 1;

    public override string ToString() => $"{Start}–{End}";
}

/// <param name="Portrait">「圖示」欄的左右邊界。</param>
/// <param name="Route">「線」欄。</param>
/// <param name="Name">「名」欄。</param>
/// <param name="Rows">每名隊友那一列的上下邊界，依頁面順序。</param>
/// <param name="Cards">每名隊友的立繪卡：圖示格扣掉格線內側那圈白縫，依頁面順序。</param>
sealed record Layout(Span Portrait, Span Route, Span Name, IReadOnlyList<Span> Rows, IReadOnlyList<Rectangle> Cards)
{
    public static Layout Detect(Pixels pixels, PageSpec page)
    {
        var body = DetectRows(pixels);
        if (body.Count < page.Skip + page.Count)
        {
            throw new InvalidDataException(
                $"第 {page.Page} 頁只找到 {body.Count} 列（{string.Join(" ", body)}），manifest 說有 {page.Skip}＋{page.Count} 列");
        }

        var rows = body.Skip(page.Skip).Take(page.Count).ToList();
        var lines = DetectColumnLines(pixels, rows[0].Start, rows[^1].End);
        if (lines.Count < 4)
        {
            throw new InvalidDataException($"第 {page.Page} 頁只找到 {lines.Count} 條直線：{string.Join(" ", lines)}");
        }

        static Span Between(Span left, Span right) => new(left.End + 1, right.Start - 1);
        var portrait = Between(lines[0], lines[1]);
        var cards = rows.Select(row => DetectCard(pixels, portrait, row)).ToList();
        return new Layout(portrait, Between(lines[1], lines[2]), Between(lines[2], lines[3]), rows, cards);
    }

    /// <summary>
    /// 第 <paramref name="row"/> 名隊友（1 起算）的裁切範圍：整張立繪卡，兩邊對稱修到剛好是成品的比例。
    /// 卡幾乎都是 262×536，跟 122:250 差不到 1px，修掉的只是外框最外緣；縮成 244×500 仍是縮小。
    /// 第 15 頁後兩名的圖比格子矮，修的是左右兩側，而且原圖比成品小，成品是放大出來的。
    /// </summary>
    public RectangleF Crop(int row)
    {
        var card = Cards[row - 1];
        var ratio = (float)Portraits.Width / Portraits.Height;
        var width = Math.Min(card.Width, card.Height * ratio);
        var height = width / ratio;
        return new RectangleF(card.X + (card.Width - width) / 2, card.Y + (card.Height - height) / 2, width, height);
    }

    /// <summary>除錯用：左邊 700px 每一行在表身高度裡的深色比例。</summary>
    public static void PrintColumnProfile(Pixels pixels)
    {
        var body = DetectRows(pixels);
        int top = body[0].Start, bottom = body[^1].End;
        for (var x = 0; x < 700; x++)
        {
            var dark = 0;
            for (var y = top; y <= bottom; y++)
            {
                if (pixels.Dark(x, y)) dark++;
            }

            Console.Write($"{x}:{dark * 100 / (bottom - top + 1)} ");
        }

        Console.WriteLine();
    }

    public string Describe(PageSpec page)
    {
        var gaps = Rows.Zip(Cards, (row, card) =>
            $"{card.Left - Portrait.Start}/{card.Top - row.Start}/{Portrait.End + 1 - card.Right}/{row.End + 1 - card.Bottom}");
        return $"第 {page.Page:00} 頁：圖示 {Portrait}、線 {Route}、名 {Name}、列 {string.Join(" ", Rows)}\n" +
            $"  白縫（左/上/右/下）{string.Join(" ", gaps)}";
    }

    /// <summary>
    /// 橫線：詳情欄那一段九成以上是深色的像素列。兩條線之間要超過 300px 才算一列——
    /// 表頭那條暗紅色帶子裡夾著白字，會切出幾道細縫，那些不是列。
    /// </summary>
    private static List<Span> DetectRows(Pixels pixels)
    {
        int from = (int)(pixels.Width * 0.3), to = (int)(pixels.Width * 0.95);
        var rows = new List<Span>();
        int? lastLine = null;

        for (var y = 0; y < pixels.Height; y++)
        {
            var dark = 0;
            for (var x = from; x < to; x++)
            {
                if (pixels.Dark(x, y)) dark++;
            }

            if (dark < (to - from) * 0.9) continue;
            if (lastLine is int previous && y - previous > 300) rows.Add(new Span(previous + 1, y - 1));
            lastLine = y;
        }

        return rows;
    }

    /// <summary>
    /// 直線：只看左邊三成（圖示、線、名三欄）。光看「整欄都是深色」不夠——頭像多半是深色調，
    /// 第 10 頁的圖示格裡整段都有七成到九成九是深色，連頭像自己的邊框都到 99%。真正的框線是
    /// 幾乎全黑、最多幾 px 寬、而且兩側貼著白縫的那幾條。
    /// </summary>
    private static List<Span> DetectColumnLines(Pixels pixels, int top, int bottom)
    {
        var limit = (int)(pixels.Width * 0.3);
        var share = new double[limit];
        for (var x = 0; x < limit; x++)
        {
            var dark = 0;
            for (var y = top; y <= bottom; y++)
            {
                if (pixels.Dark(x, y)) dark++;
            }

            share[x] = (double)dark / (bottom - top + 1);
        }

        bool White(int x) => x < 0 || x >= limit || share[x] < 0.2;

        var lines = new List<Span>();
        for (var x = 0; x < limit; x++)
        {
            if (share[x] < 0.97) continue;

            var end = x;
            while (end + 1 < limit && share[end + 1] >= 0.97) end++;
            if (end - x < 6 && White(x - 2) && White(end + 2)) lines.Add(new Span(x, end));
            x = end;
        }

        return lines;
    }

    /// <summary>
    /// 立繪卡跟格線之間隔著一圈白縫，縮圖時混進來，圓角外緣就會多一道白邊。從格子四邊往內掃，
    /// 八成以上是白底的線都算縫。卡的外框是深色的，就算畫面上有白衣服蓋到邊，也蓋不到八成。
    /// 第 15 頁後兩名的圖比格子矮，上下各空出三五十 px，一樣掃得掉。
    /// </summary>
    private static Rectangle DetectCard(Pixels pixels, Span columns, Span rows)
    {
        bool GapColumn(int x) => Share(rows, y => pixels.Light(x, y)) >= 0.8;
        bool GapRow(int y) => Share(columns, x => pixels.Light(x, y)) >= 0.8;

        int left = columns.Start, right = columns.End, top = rows.Start, bottom = rows.End;
        while (left < right && GapColumn(left)) left++;
        while (right > left && GapColumn(right)) right--;
        while (top < bottom && GapRow(top)) top++;
        while (bottom > top && GapRow(bottom)) bottom--;
        return Rectangle.FromLTRB(left, top, right + 1, bottom + 1);
    }

    private static double Share(Span span, Func<int, bool> test)
    {
        var hits = 0;
        for (var i = span.Start; i <= span.End; i++)
        {
            if (test(i)) hits++;
        }

        return (double)hits / span.Length;
    }
}

static class Portraits
{
    /// <summary>頁面上 <c>.mate-portrait</c> 的尺寸：一張立繪卡擺成 122×250。</summary>
    public const int DisplayWidth = 122;

    public const int DisplayHeight = 250;

    /// <summary>檔案存兩倍，高解析度螢幕上一個像素對一個像素，不會糊。</summary>
    public const int Scale = 2;

    /// <summary>檔案本身的尺寸，244×500。</summary>
    public const int Width = DisplayWidth * Scale;

    public const int Height = DisplayHeight * Scale;

    public static string FileName(int page, int row) => $"{page:00}-{row}.jpg";

    public static void Write(Bitmap source, PageSpec page, Layout layout, string directory)
    {
        Directory.CreateDirectory(directory);
        var jpeg = ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == ImageFormat.Jpeg.Guid);
        using var quality = new EncoderParameters(1);
        quality.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 90L);

        for (var row = 1; row <= page.Count; row++)
        {
            var crop = layout.Crop(row);
            using var portrait = new Bitmap(Width, Height, PixelFormat.Format24bppRgb);
            using (var g = Graphics.FromImage(portrait))
            using (var edges = new ImageAttributes())
            {
                Sheets.HighQuality(g);
                // 不設的話縮圖時邊緣會混進裁切框外的像素——這裡就是那圈白縫
                edges.SetWrapMode(WrapMode.TileFlipXY);
                g.DrawImage(source, new Rectangle(0, 0, Width, Height),
                    crop.X, crop.Y, crop.Width, crop.Height, GraphicsUnit.Pixel, edges);
            }

            portrait.Save(Path.Combine(directory, FileName(page.Page, row)), jpeg, quality);
        }
    }
}

static class CompanionData
{
    /// <summary>那一頁的資料裡，第幾名 → 原表「名」格的寫法（有稱號就是「稱號·名字」）。</summary>
    public static Dictionary<int, string> Names(string directory, int page)
    {
        var names = new Dictionary<int, string>();
        var path = Path.Combine(directory, $"{page:00}.json");
        if (!File.Exists(path)) return names;

        using var json = JsonDocument.Parse(File.ReadAllText(path));
        foreach (var entry in json.RootElement.EnumerateArray())
        {
            var id = entry.GetProperty("id").GetString()!;
            var title = entry.TryGetProperty("title", out var t) && t.ValueKind == JsonValueKind.String
                ? t.GetString()
                : null;
            names[entry.GetProperty("row").GetInt32()] = title is null ? id : $"{title}·{id}";
        }

        return names;
    }
}

static class Sheets
{
    private const string FontFamily = "Microsoft JhengHei";

    /// <summary>頁面上 <c>.mate-portrait</c> 的圓角；檢查表照著畫，看的就是頁面上那個樣子。</summary>
    private const int Radius = 12;

    public static void HighQuality(Graphics g)
    {
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.SmoothingMode = SmoothingMode.HighQuality;
        g.CompositingQuality = CompositingQuality.HighQuality;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
    }

    /// <summary>
    /// 線、名、詳情三欄的原尺寸截圖。一頁拆成兩張：整頁一張太高，看圖時會被縮小，
    /// 那就失去放大的意義了。
    /// </summary>
    public static void Zoom(Bitmap source, PageSpec page, Layout layout, string outDir)
    {
        var half = page.Count <= 3 ? page.Count : (page.Count + 1) / 2;
        var groups = half == page.Count
            ? new[] { ("", 1, page.Count) }
            : new[] { ("a", 1, half), ("b", half + 1, page.Count) };

        var left = layout.Route.Start - 2;
        foreach (var (suffix, first, last) in groups)
        {
            var top = layout.Rows[first - 1].Start - 2;
            var bottom = layout.Rows[last - 1].End + 2;
            using var zoom = source.Clone(
                new Rectangle(left, top, source.Width - left, bottom - top + 1), PixelFormat.Format24bppRgb);
            zoom.Save(Path.Combine(outDir, $"zoom-{page.Page:00}{suffix}.png"), ImageFormat.Png);
        }
    }

    /// <summary>一頁的圖示格原尺寸並排，畫上偵測到的裁切框：框要貼著立繪卡，不含外面那圈白縫。</summary>
    public static void Grid(Bitmap source, PageSpec page, Layout layout, string outDir)
    {
        const int gap = 16, head = 32;
        var cellW = layout.Portrait.Length;
        var cellH = layout.Rows.Max(r => r.Length);

        using var sheet = new Bitmap(gap + page.Count * (cellW + gap), head + cellH + gap, PixelFormat.Format24bppRgb);
        using var g = Graphics.FromImage(sheet);
        HighQuality(g);
        g.Clear(Color.White);
        using var font = new Font(FontFamily, 13f, GraphicsUnit.Pixel);
        using var red = new Pen(Color.Red, 1f);

        for (var row = 1; row <= page.Count; row++)
        {
            var cell = layout.Rows[row - 1];
            var x = gap + (row - 1) * (cellW + gap);
            g.DrawImage(source, new Rectangle(x, head, cellW, cell.Length),
                layout.Portrait.Start, cell.Start, cellW, cell.Length, GraphicsUnit.Pixel);

            var crop = layout.Crop(row);
            g.DrawRectangle(red, x + crop.X - layout.Portrait.Start, head + crop.Y - cell.Start, crop.Width, crop.Height);
            g.DrawString($"#{row}  {crop.Width:0.#}×{crop.Height:0.#}", font, Brushes.Black, x, 10);
        }

        sheet.Save(Path.Combine(outDir, $"grid-{page.Page:00}.png"), ImageFormat.Png);
    }

    /// <summary>
    /// 每名隊友一欄：原圖的圖示格（畫上裁切框）與「名」格並排，底下是 wwwroot 裡的成品照頁面上的樣子
    /// （縮回顯示尺寸、圓角），再底下是檔名、檔案尺寸與 Data/companions 登記在這一列的名字。
    /// 三樣對得上、尺寸沒變紅，才算這張立繪沒裁壞、沒放錯人。
    /// </summary>
    public static void Check(Bitmap source, PageSpec page, Layout layout, Paths paths)
    {
        const float scale = 0.5f;
        const int gap = 20;
        var names = CompanionData.Names(paths.Data, page.Page);
        var cellW = (int)(layout.Portrait.Length * scale);
        var nameW = (int)(layout.Name.Length * scale);
        var cellH = (int)(layout.Rows.Max(r => r.Length) * scale);
        var colW = Math.Max(cellW + 4 + nameW, Portraits.DisplayWidth);

        using var sheet = new Bitmap(
            gap + page.Count * (colW + gap), gap + cellH + 12 + Portraits.DisplayHeight + 12 + 56 + gap,
            PixelFormat.Format24bppRgb);
        using var g = Graphics.FromImage(sheet);
        HighQuality(g);
        g.Clear(Color.FromArgb(250, 245, 242));
        using var font = new Font(FontFamily, 20f, GraphicsUnit.Pixel);
        using var small = new Font(FontFamily, 14f, GraphicsUnit.Pixel);
        using var red = new Pen(Color.Red, 1.5f);
        using var rim = new Pen(Color.FromArgb(181, 101, 79), 2f);

        for (var row = 1; row <= page.Count; row++)
        {
            var cell = layout.Rows[row - 1];
            var x = gap + (row - 1) * (colW + gap);
            var y = gap;

            var h = (int)(cell.Length * scale);
            g.DrawImage(source, new Rectangle(x, y, cellW, h),
                layout.Portrait.Start, cell.Start, layout.Portrait.Length, cell.Length, GraphicsUnit.Pixel);
            var crop = layout.Crop(row);
            g.DrawRectangle(red,
                x + (crop.X - layout.Portrait.Start) * scale, y + (crop.Y - cell.Start) * scale,
                crop.Width * scale, crop.Height * scale);
            g.DrawImage(source, new Rectangle(x + cellW + 4, y, nameW, h),
                layout.Name.Start, cell.Start, layout.Name.Length, cell.Length, GraphicsUnit.Pixel);

            y += cellH + 12;
            var frame = new Rectangle(x, y, Portraits.DisplayWidth, Portraits.DisplayHeight);
            using var shipped = new Bitmap(Path.Combine(paths.Portraits, Portraits.FileName(page.Page, row)));
            using (var clip = RoundedRectangle(frame, Radius))
            {
                g.SetClip(clip);
                g.DrawImage(shipped, frame);
                g.ResetClip();
                g.DrawPath(rim, clip);
            }

            y += Portraits.DisplayHeight + 12;
            // 比的是檔案本身，不是畫出來的框——框永遠是顯示尺寸，檔案縮水了在這裡看不出來
            var sized = shipped.Width == Portraits.Width && shipped.Height == Portraits.Height;
            g.DrawString($"{Portraits.FileName(page.Page, row)}  {shipped.Width}×{shipped.Height}",
                small, sized ? Brushes.Gray : Brushes.Red, x, y);
            var name = names.GetValueOrDefault(row);
            g.DrawString(name ?? "（資料裡沒有這一列）", font, name is null ? Brushes.Red : Brushes.Black, x, y + 20);
        }

        sheet.Save(Path.Combine(paths.Out, $"check-{page.Page:00}.png"), ImageFormat.Png);
    }

    private static GraphicsPath RoundedRectangle(Rectangle box, int radius)
    {
        var d = radius * 2;
        var path = new GraphicsPath();
        path.AddArc(box.Left, box.Top, d, d, 180, 90);
        path.AddArc(box.Right - d, box.Top, d, d, 270, 90);
        path.AddArc(box.Right - d, box.Bottom - d, d, d, 0, 90);
        path.AddArc(box.Left, box.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}
