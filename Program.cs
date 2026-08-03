using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ApkBuilder;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
    }
}

internal sealed class MainForm : Form
{
    private readonly TextBox imagePath = new() { ReadOnly = true };
    private readonly TextBox appName = new();
    private readonly ComboBox brand = NewCombo("Ulefone", "RugOne", "自定义");
    private readonly TextBox iconPath = new() { ReadOnly = true, Enabled = false };
    private readonly TextBox outputPath = new() { ReadOnly = true };
    private readonly PictureBox preview = new() { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.White, BorderStyle = BorderStyle.FixedSingle };
    private readonly ComboBox orientationMode = NewCombo("自动识别", "锁定竖屏", "锁定横屏");
    private readonly ComboBox scaleMode = NewCombo("完整显示（留白）", "填满屏幕（可能裁切）", "拉伸铺满");
    private readonly TextBox backgroundColor = new() { Text = "#FFFFFF" };
    private readonly CheckBox immersive = new() { Text = "沉浸式全屏", Checked = true, AutoSize = true };
    private readonly CheckBox keepAwake = new() { Text = "保持屏幕常亮", Checked = true, AutoSize = true };
    private readonly TextBox packageName = new() { PlaceholderText = "留空则自动生成" };
    private readonly NumericUpDown versionCode = new() { Minimum = 1, Maximum = 2_000_000_000, Value = 1 };
    private readonly TextBox versionName = new() { Text = "1.0" };
    private readonly TextBox outputFileName = new() { PlaceholderText = "留空则使用 APP 名称" };
    private readonly Label detectedInfo = new() { Text = "尚未选择图片", AutoSize = true, ForeColor = Color.DimGray };
    private readonly TextBox log = new() { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, BackColor = Color.FromArgb(28, 31, 36), ForeColor = Color.Gainsboro, Font = new Font("Consolas", 9F) };
    private readonly Button buildButton = new() { Text = "生成 APK", Height = 46, BackColor = Color.FromArgb(255, 122, 0), ForeColor = Color.White, FlatStyle = FlatStyle.Flat };

    public MainForm()
    {
        Text = "Retail Showcase APK Builder";
        ClientSize = new Size(980, 720);
        MinimumSize = new Size(900, 650);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Microsoft YaHei UI", 9.5F);
        BackColor = Color.FromArgb(245, 246, 248);
        outputPath.Text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "Generated-APK");

        var header = new Panel { Dock = DockStyle.Top, Height = 76, BackColor = Color.FromArgb(25, 28, 34), Padding = new Padding(22, 12, 10, 8) };
        header.Controls.Add(new Label { Text = "Retail Showcase APK Builder", ForeColor = Color.White, Font = new Font("Microsoft YaHei UI", 17F, FontStyle.Bold), AutoSize = true, Location = new Point(18, 10) });
        header.Controls.Add(new Label { Text = "Ulefone / RugOne 门店展示应用生成器", ForeColor = Color.Silver, AutoSize = true, Location = new Point(21, 45) });

        var main = new SplitContainer { Dock = DockStyle.Fill, SplitterDistance = 610, Padding = new Padding(14), IsSplitterFixed = false };
        main.Panel1.Padding = new Padding(0, 0, 10, 0);
        main.Panel2.Padding = new Padding(10, 0, 0, 0);
        var tabs = new TabControl { Dock = DockStyle.Fill };
        tabs.TabPages.Add(MakeBasicTab());
        tabs.TabPages.Add(MakeDisplayTab());
        tabs.TabPages.Add(MakeAdvancedTab());
        main.Panel1.Controls.Add(tabs);

        var right = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 4, ColumnCount = 1 };
        right.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        right.RowStyles.Add(new RowStyle(SizeType.Percent, 46));
        right.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        right.RowStyles.Add(new RowStyle(SizeType.Percent, 54));
        right.Controls.Add(new Label { Text = "图片预览", Font = new Font(Font, FontStyle.Bold), AutoSize = true }, 0, 0);
        right.Controls.Add(preview, 0, 1);
        right.Controls.Add(new Label { Text = "构建日志", Font = new Font(Font, FontStyle.Bold), AutoSize = true }, 0, 2);
        right.Controls.Add(log, 0, 3);
        main.Panel2.Controls.Add(right);

        var footer = new Panel { Dock = DockStyle.Bottom, Height = 72, Padding = new Padding(18, 12, 18, 12), BackColor = Color.White };
        buildButton.Dock = DockStyle.Right;
        buildButton.Width = 190;
        buildButton.Click += async (_, _) => await BuildApkAsync();
        footer.Controls.Add(buildButton);
        footer.Controls.Add(new Label { Text = "生成的 APK 不申请网络、存储等权限", AutoSize = true, ForeColor = Color.DimGray, Location = new Point(18, 27) });

        Controls.Add(main);
        Controls.Add(footer);
        Controls.Add(header);

        brand.SelectedIndexChanged += (_, _) => iconPath.Enabled = brand.SelectedItem?.ToString() == "自定义";
        scaleMode.SelectedIndexChanged += (_, _) => preview.SizeMode = scaleMode.SelectedIndex switch { 1 => PictureBoxSizeMode.CenterImage, 2 => PictureBoxSizeMode.StretchImage, _ => PictureBoxSizeMode.Zoom };
    }

    private TabPage MakeBasicTab()
    {
        var page = NewPage("基本设置");
        var grid = NewGrid(6);
        AddRow(grid, 0, "产品图片", imagePath, MakeButton("选择图片", SelectImage));
        AddRow(grid, 1, "APP 名称", appName, null);
        AddRow(grid, 2, "品牌预设", brand, null);
        AddRow(grid, 3, "自定义图标", iconPath, MakeButton("选择图标", SelectIcon));
        AddRow(grid, 4, "输出目录", outputPath, MakeButton("选择目录", SelectOutput));
        AddRow(grid, 5, "图片信息", detectedInfo, null);
        page.Controls.Add(grid);
        return page;
    }

    private TabPage MakeDisplayTab()
    {
        var page = NewPage("显示设置");
        var grid = NewGrid(5);
        AddRow(grid, 0, "屏幕方向", orientationMode, null);
        AddRow(grid, 1, "图片适配", scaleMode, null);
        AddRow(grid, 2, "背景颜色", backgroundColor, MakeButton("选择颜色", SelectColor));
        var checks = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight };
        checks.Controls.Add(immersive); checks.Controls.Add(keepAwake);
        AddRow(grid, 3, "展示行为", checks, null);
        AddRow(grid, 4, "说明", new Label { Text = "完整显示不裁切；填满屏幕会裁切图片边缘。", ForeColor = Color.DimGray, AutoSize = true }, null);
        page.Controls.Add(grid);
        return page;
    }

    private TabPage MakeAdvancedTab()
    {
        var page = NewPage("高级设置");
        var grid = NewGrid(4);
        AddRow(grid, 0, "Android 包名", packageName, null);
        var versions = new FlowLayoutPanel { Dock = DockStyle.Fill };
        versions.Controls.Add(new Label { Text = "Version Code", AutoSize = true, Margin = new Padding(0, 8, 5, 0) });
        versions.Controls.Add(versionCode);
        versions.Controls.Add(new Label { Text = "Version Name", AutoSize = true, Margin = new Padding(18, 8, 5, 0) });
        versionName.Width = 100; versions.Controls.Add(versionName);
        AddRow(grid, 1, "版本", versions, null);
        AddRow(grid, 2, "APK 文件名", outputFileName, null);
        AddRow(grid, 3, "包名示例", new Label { Text = "com.ulefone.showcase.productname", ForeColor = Color.DimGray, AutoSize = true }, null);
        page.Controls.Add(grid);
        return page;
    }

    private static ComboBox NewCombo(params string[] items)
    {
        var combo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        combo.Items.AddRange(items); combo.SelectedIndex = 0; return combo;
    }

    private static TabPage NewPage(string text) => new(text) { Padding = new Padding(16), BackColor = Color.White };
    private static TableLayoutPanel NewGrid(int rows)
    {
        var grid = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 3, RowCount = rows };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 115)); grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 105));
        for (int i = 0; i < rows; i++) grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        return grid;
    }

    private static void AddRow(TableLayoutPanel grid, int row, string label, Control input, Control? button)
    {
        grid.Controls.Add(new Label { Text = label, Anchor = AnchorStyles.Left, AutoSize = true }, 0, row);
        input.Dock = DockStyle.Fill; input.Margin = new Padding(3, 8, 3, 8); grid.Controls.Add(input, 1, row);
        if (button is not null) { button.Dock = DockStyle.Fill; button.Margin = new Padding(3, 7, 3, 7); grid.Controls.Add(button, 2, row); }
    }

    private static Button MakeButton(string text, EventHandler click) { var b = new Button { Text = text }; b.Click += click; return b; }

    private void SelectImage(object? sender, EventArgs e)
    {
        using var dialog = new OpenFileDialog { Filter = "图片文件|*.jpg;*.jpeg;*.png|JPEG|*.jpg;*.jpeg|PNG|*.png" };
        if (dialog.ShowDialog() != DialogResult.OK) return;
        imagePath.Text = dialog.FileName;
        if (string.IsNullOrWhiteSpace(appName.Text)) appName.Text = Path.GetFileNameWithoutExtension(dialog.FileName);
        preview.Image?.Dispose(); preview.Image = Image.FromFile(dialog.FileName);
        detectedInfo.Text = $"{preview.Image.Width} × {preview.Image.Height} · {(preview.Image.Width > preview.Image.Height ? "横版" : "竖版")}";
    }

    private void SelectIcon(object? sender, EventArgs e)
    {
        using var dialog = new OpenFileDialog { Filter = "PNG 图标|*.png|JPEG 图标|*.jpg;*.jpeg" };
        if (dialog.ShowDialog() == DialogResult.OK) { iconPath.Text = dialog.FileName; brand.SelectedItem = "自定义"; }
    }

    private void SelectOutput(object? sender, EventArgs e) { using var d = new FolderBrowserDialog { SelectedPath = outputPath.Text }; if (d.ShowDialog() == DialogResult.OK) outputPath.Text = d.SelectedPath; }
    private void SelectColor(object? sender, EventArgs e) { using var d = new ColorDialog { Color = ParseColor(backgroundColor.Text) }; if (d.ShowDialog() == DialogResult.OK) backgroundColor.Text = $"#{d.Color.R:X2}{d.Color.G:X2}{d.Color.B:X2}"; }

    private async Task BuildApkAsync()
    {
        if (!File.Exists(imagePath.Text)) { MessageBox.Show("请先选择产品图片。"); return; }
        string name = appName.Text.Trim();
        if (name.Length == 0 || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) { MessageBox.Show("请输入有效的 APP 名称。"); return; }
        string icon = brand.SelectedItem?.ToString() == "自定义" ? iconPath.Text : Path.Combine(AppContext.BaseDirectory, "logos", brand.SelectedItem + ".png");
        if (!File.Exists(icon)) { MessageBox.Show("请选择有效的 APP 图标。"); return; }
        string customPackage = packageName.Text.Trim();
        if (customPackage.Length > 0 && !Regex.IsMatch(customPackage, @"^[a-zA-Z][a-zA-Z0-9_]*(\.[a-zA-Z][a-zA-Z0-9_]*)+$")) { MessageBox.Show("Android 包名格式不正确。"); return; }
        if (!Regex.IsMatch(backgroundColor.Text.Trim(), @"^#[0-9A-Fa-f]{6}$")) { MessageBox.Show("背景颜色必须为 #RRGGBB 格式。"); return; }

        var options = new BuildOptions(name, imagePath.Text, icon, brand.SelectedItem!.ToString()!, outputPath.Text, orientationMode.SelectedIndex, scaleMode.SelectedIndex,
            backgroundColor.Text.ToUpperInvariant(), immersive.Checked, keepAwake.Checked, customPackage, (int)versionCode.Value, versionName.Text.Trim(), outputFileName.Text.Trim());
        buildButton.Enabled = false; log.Clear();
        try
        {
            string result = await Task.Run(() => Build(options));
            MessageBox.Show($"APK 生成成功：\n{result}", "完成");
            Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{result}\"") { UseShellExecute = true });
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "生成失败", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        finally { buildButton.Enabled = true; }
    }

    private string Build(BuildOptions o)
    {
        string root = AppContext.BaseDirectory, template = Path.Combine(root, "template"), tools = Path.Combine(root, "android-tools");
        RequireDirectory(template, "模板"); RequireDirectory(tools, "Android 编译工具");
        string work = Path.Combine(Path.GetTempPath(), "RetailShowcaseApkBuilder", Guid.NewGuid().ToString("N")); Directory.CreateDirectory(work); CopyDirectory(template, work);
        int width, height; using (var img = Image.FromFile(o.Image)) { width = img.Width; height = img.Height; }
        string screenOrientation = o.OrientationIndex switch { 1 => "portrait", 2 => "landscape", _ => width > height ? "landscape" : "portrait" };
        string idBrand = o.Brand == "自定义" ? "custom" : o.Brand.ToLowerInvariant();
        string hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(idBrand + ":" + o.Name))).ToLowerInvariant()[..12];
        string appId = o.Package.Length > 0 ? o.Package : $"com.{idBrand}.showcase.p{hash}";
        string scale = o.ScaleIndex switch { 1 => "CENTER_CROP", 2 => "FIT_XY", _ => "FIT_CENTER" };

        Replace(Path.Combine(work, "app", "build.gradle.kts"), ("__APPLICATION_ID__", appId), ("__ORIENTATION__", screenOrientation), ("__VERSION_CODE__", o.VersionCode.ToString()), ("__VERSION_NAME__", EscapeKotlin(o.VersionName)));
        Replace(Path.Combine(work, "app", "src", "main", "java", "com", "ulefone", "retailshowcase", "MainActivity.java"),
            ("__BACKGROUND_COLOR__", "0xFF" + o.Background[1..] + "L"), ("__SCALE_TYPE__", scale), ("__KEEP_AWAKE__", o.KeepAwake ? "getWindow().addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON);" : ""),
            ("__IMMERSIVE_FLAGS__", o.Immersive ? "FLAGS" : "View.SYSTEM_UI_FLAG_VISIBLE"));
        string values = Path.Combine(work, "app", "src", "main", "res", "values"); Directory.CreateDirectory(values);
        File.WriteAllText(Path.Combine(values, "strings.xml"), $"<?xml version=\"1.0\" encoding=\"utf-8\"?><resources><string name=\"app_name\">{System.Security.SecurityElement.Escape(o.Name)}</string></resources>", new UTF8Encoding(false));
        string drawable = Path.Combine(work, "app", "src", "main", "res", "drawable-nodpi"); Directory.CreateDirectory(drawable);
        File.Copy(o.Image, Path.Combine(drawable, "showcase" + Path.GetExtension(o.Image).ToLowerInvariant()), true); File.Copy(o.Icon, Path.Combine(drawable, "app_icon" + Path.GetExtension(o.Icon).ToLowerInvariant()), true);
        string manifest = Path.Combine(work, "app", "src", "main", "AndroidManifest.xml"); Replace(manifest, ("@drawable/app_icon", "@drawable/app_icon"));

        string javaHome = Directory.GetDirectories(Path.Combine(tools, "jdk")).First(), sdk = Path.Combine(tools, "sdk");
        string gradle = Directory.GetFiles(Path.Combine(tools, "gradle"), "gradle.bat", SearchOption.AllDirectories).First();
        Append($"应用：{o.Name}\r\n包名：{appId}\r\n方向：{screenOrientation}\r\n版本：{o.VersionName} ({o.VersionCode})");
        var psi = new ProcessStartInfo(gradle, "--no-daemon assembleRelease") { WorkingDirectory = work, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
        psi.Environment["JAVA_HOME"] = javaHome; psi.Environment["ANDROID_HOME"] = sdk; psi.Environment["ANDROID_SDK_ROOT"] = sdk;
        using var process = Process.Start(psi) ?? throw new InvalidOperationException("无法启动 Android 构建工具。");
        process.OutputDataReceived += (_, e) => { if (e.Data is not null) Append(e.Data); }; process.ErrorDataReceived += (_, e) => { if (e.Data is not null) Append(e.Data); };
        process.BeginOutputReadLine(); process.BeginErrorReadLine(); process.WaitForExit(); if (process.ExitCode != 0) throw new InvalidOperationException("构建失败，请查看日志。");
        string apk = Directory.GetFiles(Path.Combine(work, "app", "build", "outputs", "apk"), "*-release.apk", SearchOption.AllDirectories).Single();
        Directory.CreateDirectory(o.Output); string fileName = (o.OutputFile.Length > 0 ? o.OutputFile : o.Name) + ".apk"; string destination = Path.Combine(o.Output, fileName); File.Copy(apk, destination, true); Append("生成成功：" + destination); return destination;
    }

    private void Append(string message) { if (InvokeRequired) BeginInvoke(() => Append(message)); else log.AppendText(message + Environment.NewLine); }
    private static void Replace(string file, params (string Key, string Value)[] values) { string text = File.ReadAllText(file); foreach (var v in values) text = text.Replace(v.Key, v.Value); File.WriteAllText(file, text, new UTF8Encoding(false)); }
    private static string EscapeKotlin(string value) => value.Replace("\\", "\\\\").Replace("\"", "\\\"");
    private static Color ParseColor(string value) { try { return ColorTranslator.FromHtml(value); } catch { return Color.White; } }
    private static void RequireDirectory(string path, string name) { if (!Directory.Exists(path)) throw new DirectoryNotFoundException($"找不到{name}：{path}"); }
    private static void CopyDirectory(string source, string target) { Directory.CreateDirectory(target); foreach (string file in Directory.GetFiles(source)) File.Copy(file, Path.Combine(target, Path.GetFileName(file)), true); foreach (string dir in Directory.GetDirectories(source)) CopyDirectory(dir, Path.Combine(target, Path.GetFileName(dir))); }
    private sealed record BuildOptions(string Name, string Image, string Icon, string Brand, string Output, int OrientationIndex, int ScaleIndex, string Background, bool Immersive, bool KeepAwake, string Package, int VersionCode, string VersionName, string OutputFile);
}
