#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ApkBuilder;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        var form = new MainForm();
        if (args.Length > 0) form.QueueStartupFiles(args.Where(File.Exists));
        Application.Run(form);
    }
}

internal sealed class MainForm : Form
{
    private readonly TextBox imagePath = ModernTextBox(true);
    private readonly TextBox appName = ModernTextBox(false);
    private readonly TextBox outputPath = ModernTextBox(true);
    private readonly DataGridView taskGrid = CreateTaskGrid();
    private readonly Label taskCountLabel = new() { Text = "0 张", AutoSize = true, ForeColor = Color.FromArgb(78, 86, 99), TextAlign = ContentAlignment.MiddleLeft };
    private readonly Label selectedCountLabel = new() { Text = "已选 0", AutoSize = true, ForeColor = Color.FromArgb(78, 86, 99), TextAlign = ContentAlignment.MiddleLeft };
    private readonly Label readySummaryLabel = new() { Text = "尚未导入产品", AutoSize = true, ForeColor = Color.FromArgb(45, 55, 72), Font = new Font("Microsoft YaHei UI", 10.5F, FontStyle.Bold) };
    private readonly Label readyDetailsLabel = new() { Text = "导入图片后即可开始配置", AutoSize = true, ForeColor = Color.FromArgb(100, 111, 128), Font = new Font("Microsoft YaHei UI", 9F) };
    private readonly Label previewTitleLabel = new() { Text = "设备预览", AutoSize = true, ForeColor = Color.FromArgb(25, 34, 48), Font = new Font("Microsoft YaHei UI", 12.5F, FontStyle.Bold) };
    private readonly Label editorTitleLabel = new() { Text = "编辑产品", AutoSize = true, ForeColor = Color.FromArgb(25, 34, 48), Font = new Font("Microsoft YaHei UI", 11F, FontStyle.Bold) };
    private readonly Label orientationHintLabel = new() { Text = "平板可翻转 · 手机锁定竖屏", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, ForeColor = Color.FromArgb(100, 111, 128), Font = new Font("Microsoft YaHei UI", 9F), AutoEllipsis = false };
    private readonly Label imageInfo = new() { Text = "尚未选择图片 · 支持多选、文件夹导入和拖放", AutoSize = true, ForeColor = Color.FromArgb(107, 114, 128) };
    private readonly Label selectedPathLabel = new() { Text = "选择产品后在这里显示完整图片路径", AutoSize = false, Dock = DockStyle.Fill, ForeColor = Color.FromArgb(100, 111, 128), Font = new Font("Segoe UI", 9.5F), TextAlign = ContentAlignment.MiddleLeft };
    private readonly FluentComboBox previewPicker = new() { DropDownStyle = ComboBoxStyle.DropDownList, DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = 30, FlatStyle = FlatStyle.Flat, Dock = DockStyle.Fill, Font = new Font("Microsoft YaHei UI", 10F, FontStyle.Bold), BackColor = Color.White, ForeColor = Color.FromArgb(35, 43, 56), IntegralHeight = false, DropDownHeight = 300 };
    private readonly CheckBox autoNameCheck = new() { Text = "使用图片名称", Checked = true, AutoSize = false, Size = new Size(132, 34), Anchor = AnchorStyles.Left | AnchorStyles.Top, Padding = new Padding(4, 0, 0, 0), ForeColor = Color.FromArgb(65, 76, 93), Font = new Font("Microsoft YaHei UI", 9F), CheckAlign = ContentAlignment.MiddleLeft, TextAlign = ContentAlignment.MiddleLeft };
    private readonly StepIndicator workflowSteps = new() { Dock = DockStyle.Fill, CurrentStep = 1 };
    private readonly BuildTimeline buildTimeline = new() { Dock = DockStyle.Fill };
    private readonly BuildProgressView buildProgress = new() { Dock = DockStyle.Fill, Visible = false };
    private readonly System.Windows.Forms.Timer buildProgressTimer = new() { Interval = 500 };
    private readonly Button installApkButton = ModernButton("安装 APK", Color.FromArgb(242, 243, 245), Color.FromArgb(160, 166, 174), "\uE896");
    private readonly TextBox log = new() { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, BorderStyle = BorderStyle.None, BackColor = Color.FromArgb(246, 246, 246), ForeColor = Color.FromArgb(50, 49, 48), Font = new Font("Segoe UI", 10F), Text = "等待生成…" };
    private readonly Button buildButton = ModernButton("生成 APK", Color.FromArgb(0, 103, 192), Color.White, "\uE768");
    private readonly Label validationSummary = new() { AutoSize = false, Dock = DockStyle.Fill, ForeColor = Color.FromArgb(96, 96, 96), Font = new Font("Microsoft YaHei UI", 9F), TextAlign = ContentAlignment.TopLeft };
    private readonly Label packagePreview = new() { AutoSize = false, Dock = DockStyle.Fill, ForeColor = Color.FromArgb(107, 114, 128), Font = new Font("Segoe UI", 8.5F), AutoEllipsis = true };
    private readonly Panel resultPanel = new FluentInput { Dock = DockStyle.Fill, Padding = new Padding(12, 8, 10, 8), Margin = new Padding(0, 8, 0, 0), Visible = false, BackColor = Color.FromArgb(235, 247, 238) };
    private readonly Label resultPath = new() { Dock = DockStyle.Fill, AutoEllipsis = false, ForeColor = Color.FromArgb(35, 90, 50), Font = new Font("Microsoft YaHei UI", 8F), TextAlign = ContentAlignment.MiddleLeft };
    private readonly Button openFolderButton = ModernButton("打开", Color.FromArgb(225, 240, 229), Color.FromArgb(30, 91, 50), "\uE8B7");
    private readonly Button copyPathButton = ModernButton("复制", Color.FromArgb(225, 240, 229), Color.FromArgb(30, 91, 50), "\uE8C8");
    private readonly Button landscapeButton = ModernButton("横屏", Color.White, Color.FromArgb(53, 65, 82), "\uE7F4");
    private readonly Button portraitButton = ModernButton("竖屏", Color.White, Color.FromArgb(53, 65, 82), "\uE8A7");
    private readonly DevicePreview preview = new();
    private readonly FinalIdentity previewIdentity = new();
    private readonly BrandCard ulefoneCard;
    private readonly BrandCard rugoneCard;
    private readonly List<BatchItem> batchItems = [];
    private readonly List<Image> taskThumbnails = [];
    private TableLayoutPanel? mainBodyLayout;
    private TableLayoutPanel? leftColumnLayout;
    private TableLayoutPanel? taskToolbarLayout;
    private TableLayoutPanel? previewHeaderLayout;
    private TableLayoutPanel? productionBarLayout;
    private Control? readinessPanel;
    private TableLayoutPanel? headerLayout;
    private Label? headerTitleLabel;
    private Button? previewSelectedButton;
    private Button? previewPreviousButton;
    private Button? previewNextButton;
    private string selectedBrand = "Ulefone";
    private string? detectedBrand;
    private string? lastBuiltPath;
    private bool lastBuiltIsDirectory;
    private bool syncingItem;
    private bool isBuilding;
    private readonly Stopwatch buildStopwatch = new();
    private TimeSpan currentTaskStartedAt;
    private int buildProgressTotal;
    private int buildProgressCompleted;
    private string buildProgressCurrentName = string.Empty;
    private double estimatedSecondsPerItem = 45D;
    private int activeItemIndex = -1;

    public MainForm()
    {
        Text = "Ulefone APK Builder";
        AutoScaleMode = AutoScaleMode.None;
        Rectangle workArea = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1440, 1080);
        ClientSize = new Size(
            Math.Min(1440, Math.Max(1200, workArea.Width - 56)),
            Math.Min(1096, Math.Max(800, workArea.Height - 48)));
        MinimumSize = new Size(1200, 800);
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.None;
        Padding = new Padding(1);
        Font = new Font("Segoe UI", 10F);
        BackColor = Color.FromArgb(243, 243, 243);
        AllowDrop = true;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        outputPath.Text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "Generated-APK");
        outputPath.Multiline = false;

        string logoDir = Path.Combine(AppContext.BaseDirectory, "logos");
        ulefoneCard = new BrandCard("Ulefone", Path.Combine(logoDir, "Ulefone.png"), Color.FromArgb(0, 103, 192)) { Selected = true };
        rugoneCard = new BrandCard("RugOne", Path.Combine(logoDir, "RugOne.png"), Color.FromArgb(0, 103, 192));
        ulefoneCard.Clicked += () => SelectBrand("Ulefone");
        rugoneCard.Clicked += () => SelectBrand("RugOne");

        var header = new Panel { Dock = DockStyle.Top, Height = 70, BackColor = Color.FromArgb(252, 253, 255), Padding = new Padding(24, 4, 16, 4) };
        var headerGrid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, Margin = new Padding(0), BackColor = Color.Transparent };
        headerLayout = headerGrid;
        headerGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        headerGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36.5F));
        headerGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34.5F));
        headerGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 29F));
        var brandHeader = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };
        var appMark = new FluentAppMark { Location = new Point(0, 5), Size = new Size(40, 40) };
        var title = new Label { Text = "Ulefone APK Builder", ForeColor = Color.FromArgb(22, 29, 41), Font = new Font("Segoe UI", 14F, FontStyle.Bold), AutoSize = true, Location = new Point(56, 8) };
        headerTitleLabel = title;
        brandHeader.Controls.AddRange([appMark, title]);
        var headerActions = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent, Margin = new Padding(0), Padding = new Padding(0) };
        var captionButtons = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 30, FlowDirection = FlowDirection.RightToLeft, WrapContents = false, Padding = new Padding(0), Margin = new Padding(0), BackColor = Color.Transparent };
        var minimize = CaptionButton("最小化", "\uE921"); var maximize = CaptionButton("最大化", "\uE922"); var close = CaptionButton("关闭", "\uE8BB", true);
        minimize.Click += (_, _) => WindowState = FormWindowState.Minimized;
        maximize.Click += (_, _) => ToggleMaximize();
        close.Click += (_, _) => Close();
        captionButtons.Controls.AddRange([close, maximize, minimize]);
        headerActions.Controls.Add(captionButtons);
        headerGrid.Controls.Add(brandHeader, 0, 0);
        headerGrid.Controls.Add(workflowSteps, 1, 0);
        headerGrid.Controls.Add(headerActions, 2, 0);
        header.Controls.Add(headerGrid);
        EnableHeaderDrag(header);

        var body = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2, BackColor = Color.FromArgb(244, 247, 250), Padding = new Padding(10, 12, 10, 10) };
        mainBodyLayout = body;
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 44));
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 56));
        body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        body.RowStyles.Add(new RowStyle(SizeType.Absolute, 132));
        var leftColumn = BuildLeftColumn(); leftColumn.Margin = new Padding(0, 0, 6, 8);
        var rightColumn = BuildRightColumn(); rightColumn.Margin = new Padding(6, 0, 0, 8);
        var productionBar = BuildProductionBar(); productionBar.Margin = new Padding(0);
        body.Controls.Add(leftColumn, 0, 0);
        body.Controls.Add(rightColumn, 1, 0);
        body.Controls.Add(productionBar, 0, 1);
        body.SetColumnSpan(productionBar, 2);

        Controls.Add(body);
        Controls.Add(header);

        appName.TextChanged += (_, _) => { UpdateActiveItemName(); UpdateValidation(); UpdatePreviewIdentity(); };
        outputPath.TextChanged += (_, _) => { FitOutputPathFont(); UpdateValidation(); };
        outputPath.Resize += (_, _) => FitOutputPathFont();
        previewPicker.SelectedIndexChanged += (_, _) => { if (!syncingItem && previewPicker.SelectedIndex >= 0 && previewPicker.SelectedIndex < batchItems.Count) SelectTask(previewPicker.SelectedIndex); };
        previewPicker.DrawItem += DrawPreviewPickerItem;
        autoNameCheck.CheckedChanged += (_, _) => { appName.ReadOnly = autoNameCheck.Checked; if (autoNameCheck.Checked) ResetProductName(null, EventArgs.Empty); };
        taskGrid.SelectionChanged += (_, _) => SelectActiveTaskFromGrid();
        taskGrid.CurrentCellDirtyStateChanged += (_, _) => { if (taskGrid.IsCurrentCellDirty) taskGrid.CommitEdit(DataGridViewDataErrorContexts.Commit); };
        taskGrid.CellValueChanged += (_, e) => UpdateItemFromGrid(e.RowIndex, e.ColumnIndex);
        taskGrid.CellFormatting += FormatTaskCell;
        taskGrid.DataError += (_, _) => { };
        taskGrid.Paint += PaintTaskGridEmptyState;
        buildButton.Click += async (_, _) => await BuildApkAsync();
        buildProgressTimer.Tick += (_, _) => RefreshBuildProgress();
        landscapeButton.Click += (_, _) => SetOrientation(true);
        portraitButton.Click += (_, _) => SetOrientation(false);
        openFolderButton.Click += (_, _) => OpenBuildResult();
        copyPathButton.Click += (_, _) => CopyBuildResultPath();
        installApkButton.Click += (_, _) => MessageBox.Show("请先连接开启 USB 调试的安卓设备。设备安装功能将在下一阶段接入。", "安装 APK", MessageBoxButtons.OK, MessageBoxIcon.Information);
        DragEnter += OnFilesDragEnter;
        DragDrop += OnFilesDropped;
        SelectBrand("Ulefone");
        UpdatePreviewIdentity();
        SetEditorEnabled(false);
        UpdateValidation();
        Resize += (_, _) => ApplyResponsiveLayout();
        ApplyResponsiveLayout();
    }

    internal void QueueStartupFiles(IEnumerable<string> files)
    {
        string[] pending = files
            .Where(file => new[] { ".jpg", ".jpeg", ".png" }.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        if (pending.Length > 0) Shown += (_, _) => ImportFiles(pending);
    }

    [DllImport("user32.dll")]
    private static extern bool ReleaseCapture();

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr handle, int message, IntPtr wParam, IntPtr lParam);

    private void BeginWindowDrag(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        ReleaseCapture();
        SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero);
    }

    private void EnableHeaderDrag(Control control)
    {
        if (control is Button) return;
        control.MouseDown += BeginWindowDrag;
        foreach (Control child in control.Controls) EnableHeaderDrag(child);
    }

    private void ToggleMaximize()
    {
        if (WindowState == FormWindowState.Normal) MaximizedBounds = Screen.FromControl(this).WorkingArea;
        WindowState = WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized;
    }

    private void ApplyResponsiveLayout()
    {
        if (mainBodyLayout is null || leftColumnLayout is null || taskToolbarLayout is null || previewHeaderLayout is null || productionBarLayout is null) return;

        bool compactWidth = ClientSize.Width < 1280;
        bool mediumWidth = ClientSize.Width >= 1280 && ClientSize.Width < 1380;
        bool compactHeight = ClientSize.Height < 900;

        if (headerLayout is not null)
        {
            headerLayout.ColumnStyles[0].Width = compactWidth ? 31F : 36.5F;
            headerLayout.ColumnStyles[1].Width = compactWidth ? 40F : 34.5F;
            headerLayout.ColumnStyles[2].Width = 29F;
        }
        if (headerTitleLabel is not null) headerTitleLabel.Text = compactWidth ? "Ulefone Builder" : "Ulefone APK Builder";

        mainBodyLayout.ColumnStyles[0].Width = compactWidth ? 43F : mediumWidth ? 43.5F : 44F;
        mainBodyLayout.ColumnStyles[1].Width = 100F - mainBodyLayout.ColumnStyles[0].Width;

        taskToolbarLayout.ColumnStyles[0].Width = 140;
        taskToolbarLayout.ColumnStyles[1].Width = 140;
        taskToolbarLayout.ColumnStyles[3].Width = 96;
        selectedCountLabel.Visible = !compactWidth;

        previewHeaderLayout.ColumnStyles[1].Width = compactWidth ? 38 : 42;
        previewHeaderLayout.ColumnStyles[2].Width = compactWidth ? 220 : mediumWidth ? 232 : 250;
        previewHeaderLayout.ColumnStyles[3].Width = compactWidth ? 38 : 42;

        productionBarLayout.ColumnStyles[0].Width = compactWidth ? 500 : mediumWidth ? 530 : 560;
        productionBarLayout.ColumnStyles[2].Width = compactWidth ? 0 : mediumWidth ? 180 : 190;
        productionBarLayout.ColumnStyles[3].Width = compactWidth ? 230 : mediumWidth ? 240 : 250;
        if (previewSelectedButton is not null) previewSelectedButton.Visible = !compactWidth;

        leftColumnLayout.RowStyles[0].Height = compactHeight ? 60 : 66;
        leftColumnLayout.RowStyles[2].Height = 244;
        mainBodyLayout.RowStyles[1].Height = compactHeight ? 124 : 132;
        int rowHeight = compactHeight ? 66 : 76;
        taskGrid.RowTemplate.Height = rowHeight;
        taskGrid.ColumnHeadersHeight = compactHeight ? 42 : 46;
        foreach (DataGridViewRow row in taskGrid.Rows) row.Height = rowHeight;
        orientationHintLabel.Text = compactWidth ? "平板翻转 · 手机竖屏" : "平板可翻转 · 手机锁定竖屏";
        ApplyTaskGridColumns(compactWidth);
        FitOutputPathFont();

        mainBodyLayout.PerformLayout();
        Invalidate(true);
    }

    private void ApplyTaskGridColumns(bool compactWidth)
    {
        taskGrid.Columns["Include"].Width = compactWidth ? 34 : 38;
        taskGrid.Columns["Number"].Width = 38;
        taskGrid.Columns["Number"].Visible = !compactWidth;
        taskGrid.Columns["Thumbnail"].Width = compactWidth ? 58 : 64;
        taskGrid.Columns["Name"].MinimumWidth = compactWidth ? 108 : 130;
        taskGrid.Columns["Brand"].Width = compactWidth ? 96 : 92;
        taskGrid.Columns["Direction"].Width = compactWidth ? 62 : 68;
        taskGrid.Columns["Status"].Width = compactWidth ? 62 : 70;
    }

    private void FitOutputPathFont()
    {
        if (outputPath.ClientSize.Width <= 0) return;
        float[] sizes = [9.5F, 9F, 8.5F];
        float selected = sizes[^1];
        foreach (float size in sizes)
        {
            using var candidate = new Font("Segoe UI", size);
            if (TextRenderer.MeasureText(outputPath.Text, candidate, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width <= outputPath.ClientSize.Width - 4)
            {
                selected = size;
                break;
            }
        }
        if (Math.Abs(outputPath.Font.Size - selected) > 0.05F) outputPath.Font = new Font("Segoe UI", selected);
    }

    protected override void WndProc(ref Message message)
    {
        const int WmNcHitTest = 0x0084;
        const int HtLeft = 10, HtRight = 11, HtTop = 12, HtTopLeft = 13, HtTopRight = 14;
        const int HtBottom = 15, HtBottomLeft = 16, HtBottomRight = 17;

        base.WndProc(ref message);
        if (message.Msg != WmNcHitTest || WindowState != FormWindowState.Normal || (int)message.Result != 1) return;

        const int resizeBorder = 8;
        long packedPoint = message.LParam.ToInt64();
        Point clientPoint = PointToClient(new Point((short)(packedPoint & 0xFFFF), (short)((packedPoint >> 16) & 0xFFFF)));
        bool left = clientPoint.X >= 0 && clientPoint.X < resizeBorder;
        bool right = clientPoint.X <= ClientSize.Width && clientPoint.X > ClientSize.Width - resizeBorder;
        bool top = clientPoint.Y >= 0 && clientPoint.Y < resizeBorder;
        bool bottom = clientPoint.Y <= ClientSize.Height && clientPoint.Y > ClientSize.Height - resizeBorder;

        if (left && top) message.Result = (IntPtr)HtTopLeft;
        else if (right && top) message.Result = (IntPtr)HtTopRight;
        else if (left && bottom) message.Result = (IntPtr)HtBottomLeft;
        else if (right && bottom) message.Result = (IntPtr)HtBottomRight;
        else if (left) message.Result = (IntPtr)HtLeft;
        else if (right) message.Result = (IntPtr)HtRight;
        else if (top) message.Result = (IntPtr)HtTop;
        else if (bottom) message.Result = (IntPtr)HtBottom;
    }

    private static Button CaptionButton(string accessibleName, string glyph, bool danger = false)
    {
        return new CaptionControlButton
        {
            AccessibleName = accessibleName,
            IconGlyph = glyph,
            Danger = danger,
            Size = new Size(46, 28),
            Margin = new Padding(0),
            BackColor = Color.FromArgb(252, 253, 255),
            ForeColor = Color.FromArgb(45, 52, 63),
            Cursor = Cursors.Hand
        };
    }

    private static DataGridView CreateTaskGrid()
    {
        var grid = new DataGridView
        {
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            AutoGenerateColumns = false,
            BackgroundColor = Color.FromArgb(250, 250, 250),
            BorderStyle = BorderStyle.None,
            CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
            ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None,
            ColumnHeadersHeight = 42,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
            EnableHeadersVisualStyles = false,
            GridColor = Color.FromArgb(232, 232, 232),
            MultiSelect = true,
            RowHeadersVisible = false,
            RowTemplate = { Height = 72 },
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            ShowCellErrors = false,
            ShowRowErrors = false,
            EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2,
            AccessibleName = "APK 批量任务列表"
        };
        grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Color.FromArgb(246, 248, 250),
            ForeColor = Color.FromArgb(75, 85, 99),
            Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold),
            Padding = new Padding(6, 0, 4, 0),
            SelectionBackColor = Color.FromArgb(246, 248, 250),
            SelectionForeColor = Color.FromArgb(75, 85, 99)
        };
        grid.DefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Color.White,
            ForeColor = Color.FromArgb(50, 49, 48),
            Font = new Font("Microsoft YaHei UI", 9F),
            Padding = new Padding(6, 0, 4, 0),
            SelectionBackColor = Color.FromArgb(232, 240, 248),
            SelectionForeColor = Color.FromArgb(24, 55, 86)
        };
        grid.AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle { BackColor = Color.FromArgb(252, 252, 252), SelectionBackColor = Color.FromArgb(232, 240, 248), SelectionForeColor = Color.FromArgb(24, 55, 86) };
        grid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "Include", HeaderText = "", Width = 38, SortMode = DataGridViewColumnSortMode.NotSortable });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Number", HeaderText = "#", Width = 38, ReadOnly = true, SortMode = DataGridViewColumnSortMode.NotSortable });
        grid.Columns.Add(new DataGridViewImageColumn { Name = "Thumbnail", HeaderText = "图", Width = 64, ReadOnly = true, ImageLayout = DataGridViewImageCellLayout.Zoom, SortMode = DataGridViewColumnSortMode.NotSortable });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Name", HeaderText = "APP 名称", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, MinimumWidth = 130, SortMode = DataGridViewColumnSortMode.NotSortable });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Brand", HeaderText = "品牌", Width = 92, ReadOnly = true, SortMode = DataGridViewColumnSortMode.NotSortable });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Direction", HeaderText = "方向", Width = 68, ReadOnly = true, SortMode = DataGridViewColumnSortMode.NotSortable });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Status", HeaderText = "状态", Width = 70, ReadOnly = true, SortMode = DataGridViewColumnSortMode.NotSortable });
        foreach (string columnName in new[] { "Include", "Number", "Thumbnail", "Brand", "Direction", "Status" })
        {
            grid.Columns[columnName].HeaderCell.Style.Padding = new Padding(0);
            grid.Columns[columnName].HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
            grid.Columns[columnName].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
        }
        return grid;
    }

    private void PaintTaskGridEmptyState(object? sender, PaintEventArgs e)
    {
        if (taskGrid.Rows.Count > 0 || taskGrid.ClientSize.Height < 180) return;
        Rectangle content = new(0, taskGrid.ColumnHeadersHeight, taskGrid.ClientSize.Width, taskGrid.ClientSize.Height - taskGrid.ColumnHeadersHeight);
        int centerX = content.Left + content.Width / 2;
        int centerY = content.Top + content.Height / 2;
        Rectangle iconTile = new(centerX - 34, centerY - 82, 68, 68);

        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using (var tile = new SolidBrush(Color.FromArgb(232, 242, 252))) e.Graphics.FillRoundedRectangle(tile, iconTile, 18);
        using (var iconFont = new Font("Segoe Fluent Icons", 28F, FontStyle.Regular, GraphicsUnit.Point))
            TextRenderer.DrawText(e.Graphics, "\uE91B", iconFont, iconTile, Color.FromArgb(0, 103, 192), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        using var titleFont = new Font("Microsoft YaHei UI", 12F, FontStyle.Bold);
        using var detailFont = new Font("Microsoft YaHei UI", 9.5F);
        TextRenderer.DrawText(e.Graphics, "还没有产品图片", titleFont, new Rectangle(content.X + 20, iconTile.Bottom + 16, content.Width - 40, 30), Color.FromArgb(36, 46, 61), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        TextRenderer.DrawText(e.Graphics, "点击“导入图片”，或将图片直接拖到窗口", detailFont, new Rectangle(content.X + 20, iconTile.Bottom + 48, content.Width - 40, 28), Color.FromArgb(103, 114, 130), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
    }

    private void DrawPreviewPickerItem(object? sender, DrawItemEventArgs e)
    {
        e.DrawBackground();
        if (e.Index < 0 || e.Index >= previewPicker.Items.Count) return;
        string name = Convert.ToString(previewPicker.Items[e.Index]) ?? string.Empty;
        string brand = e.Index < batchItems.Count ? batchItems[e.Index].Brand : selectedBrand;
        Image? logo = string.Equals(brand, "RugOne", StringComparison.OrdinalIgnoreCase) ? rugoneCard.Logo : ulefoneCard.Logo;
        Rectangle logoBox = new(e.Bounds.X + 7, e.Bounds.Y + 4, 36, Math.Max(16, e.Bounds.Height - 8));
        if (logo is not null)
        {
            float ratio = Math.Min((float)logoBox.Width / logo.Width, (float)logoBox.Height / logo.Height);
            int width = Math.Max(1, (int)(logo.Width * ratio));
            int height = Math.Max(1, (int)(logo.Height * ratio));
            e.Graphics.DrawImage(logo, logoBox.X + (logoBox.Width - width) / 2, logoBox.Y + (logoBox.Height - height) / 2, width, height);
        }
        Rectangle textBox = new(logoBox.Right + 8, e.Bounds.Y, Math.Max(1, e.Bounds.Right - logoBox.Right - 18), e.Bounds.Height);
        TextRenderer.DrawText(e.Graphics, name, previewPicker.Font, textBox, previewPicker.ForeColor,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        e.DrawFocusRectangle();
    }

    private Control BuildLeftColumn()
    {
        var card = CardPanel();
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(10), BackColor = Color.White };
        leftColumnLayout = layout;
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 66));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 244));

        var toolbar = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 1, Margin = new Padding(0, 0, 0, 8), BackColor = Color.White };
        taskToolbarLayout = toolbar;
        toolbar.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 140));
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 140));
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 96));
        var choose = ModernButton("导入图片", Color.FromArgb(0, 103, 204), Color.White, "\uE91B");
        var folder = ModernButton("导入目录", Color.FromArgb(246, 248, 250), Color.FromArgb(53, 65, 82), "\uE8B7");
        var refresh = ModernButton("刷新", Color.White, Color.FromArgb(53, 65, 82), "\uE72C");
        choose.Dock = folder.Dock = refresh.Dock = DockStyle.Fill;
        choose.Margin = new Padding(0, 4, 4, 4); folder.Margin = new Padding(4, 4, 4, 4); refresh.Margin = new Padding(4, 4, 0, 4);
        choose.Click += SelectImage; folder.Click += SelectImageFolder; refresh.Click += (_, _) => RefreshTaskGrid(activeItemIndex);
        var counts = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Padding = new Padding(8, 17, 0, 0), BackColor = Color.White };
        taskCountLabel.Margin = new Padding(0, 0, 10, 0); selectedCountLabel.Margin = new Padding(0);
        counts.Controls.Add(taskCountLabel); counts.Controls.Add(selectedCountLabel);
        toolbar.Controls.Add(choose, 0, 0); toolbar.Controls.Add(folder, 1, 0); toolbar.Controls.Add(counts, 2, 0); toolbar.Controls.Add(refresh, 3, 0);
        layout.Controls.Add(toolbar, 0, 0);

        var taskShell = new FluentInput { Dock = DockStyle.Fill, Padding = new Padding(1), Margin = new Padding(0, 0, 0, 8), BackColor = Color.White };
        taskGrid.Dock = DockStyle.Fill; taskShell.Controls.Add(taskGrid); layout.Controls.Add(taskShell, 0, 1);

        var editor = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(14, 10, 14, 8), Margin = new Padding(0), BackColor = Color.FromArgb(250, 251, 252) };
        editor.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        editor.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        editor.RowStyles.Add(new RowStyle(SizeType.Absolute, 72));
        editor.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
        editor.Controls.Add(editorTitleLabel, 0, 0);

        var nameRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, Margin = new Padding(0) };
        nameRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        nameRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 112));
        nameRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        nameRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 134));
        nameRow.Controls.Add(FieldLabel("APP 名称"), 0, 0);
        var nameShell = TextInputShell(appName); nameShell.Dock = DockStyle.Fill; nameShell.Margin = new Padding(0, 8, 8, 8);
        autoNameCheck.Margin = new Padding(0, 13, 0, 8);
        nameRow.Controls.Add(nameShell, 1, 0); nameRow.Controls.Add(autoNameCheck, 2, 0); editor.Controls.Add(nameRow, 0, 1);

        var brandRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, Margin = new Padding(0) };
        brandRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        brandRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 112));
        brandRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        brandRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        brandRow.Controls.Add(FieldLabel("品牌"), 0, 0);
        rugoneCard.Margin = new Padding(0, 8, 7, 8); ulefoneCard.Margin = new Padding(7, 8, 0, 8);
        brandRow.Controls.Add(rugoneCard, 1, 0); brandRow.Controls.Add(ulefoneCard, 2, 0); editor.Controls.Add(brandRow, 0, 2);

        var directionRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 1, Margin = new Padding(0) };
        directionRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        directionRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 112));
        directionRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
        directionRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
        directionRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        directionRow.Controls.Add(FieldLabel("方向"), 0, 0);
        landscapeButton.Dock = portraitButton.Dock = DockStyle.Fill;
        landscapeButton.Margin = new Padding(0, 7, 7, 7); portraitButton.Margin = new Padding(7, 7, 0, 7);
        directionRow.Controls.Add(landscapeButton, 1, 0); directionRow.Controls.Add(portraitButton, 2, 0); editor.Controls.Add(directionRow, 0, 3);

        layout.Controls.Add(editor, 0, 2);
        card.Controls.Add(layout);
        return card;
    }

    private Control BuildImportCard()
    {
        var card = CardPanel();
        var grid = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(28, 16, 28, 14), ColumnCount = 1, RowCount = 6 };
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 154));
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 60));
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        grid.Controls.Add(SectionTitle("①", "导入图片"), 0, 0);

        var dropZone = new DropZonePanel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 8) };
        dropZone.Click += SelectImage;
        grid.Controls.Add(dropZone, 0, 1);

        var actions = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, Margin = new Padding(0) };
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36)); actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36)); actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 28));
        var choose = ModernButton("选择图片", Color.FromArgb(0, 103, 204), Color.White, "\uE91B");
        var folder = ModernButton("批量导入", Color.White, Color.FromArgb(53, 65, 82), "\uE8B7");
        var clear = ModernButton("清空", Color.White, Color.FromArgb(53, 65, 82), "\uE74D");
        choose.Dock = folder.Dock = clear.Dock = DockStyle.Fill; choose.Margin = new Padding(0, 4, 7, 4); folder.Margin = new Padding(7, 4, 7, 4); clear.Margin = new Padding(7, 4, 0, 4);
        choose.Click += SelectImage; folder.Click += SelectImageFolder; clear.Click += ClearTasks;
        actions.Controls.Add(choose, 0, 0); actions.Controls.Add(folder, 1, 0); actions.Controls.Add(clear, 2, 0);
        grid.Controls.Add(actions, 0, 2);

        var summary = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0) };
        summary.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); summary.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
        taskCountLabel.Anchor = AnchorStyles.Left;
        var previewAll = ModernButton("预览全部", Color.FromArgb(248, 250, 252), Color.FromArgb(0, 94, 184), "\uE76C"); previewAll.Dock = DockStyle.Fill; previewAll.Margin = new Padding(0, 4, 0, 4); previewAll.Font = new Font("Microsoft YaHei UI", 8.5F, FontStyle.Bold);
        previewAll.Click += (_, _) => { if (batchItems.Count > 0) SelectTask(0); };
        summary.Controls.Add(taskCountLabel, 0, 0); summary.Controls.Add(previewAll, 1, 0);
        grid.Controls.Add(summary, 0, 3);

        var taskShell = new FluentInput { Dock = DockStyle.Fill, Padding = new Padding(1), Margin = new Padding(0, 0, 0, 4), BackColor = Color.White };
        taskGrid.Dock = DockStyle.Fill; taskShell.Controls.Add(taskGrid); grid.Controls.Add(taskShell, 0, 4);

        var pager = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, Margin = new Padding(0) };
        pager.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); pager.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 38)); pager.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 38));
        var previous = ModernButton("", Color.FromArgb(248, 250, 252), Color.FromArgb(53, 65, 82), "\uE76B");
        var next = ModernButton("", Color.FromArgb(248, 250, 252), Color.FromArgb(53, 65, 82), "\uE76C");
        previous.Dock = next.Dock = DockStyle.Fill; previous.Margin = new Padding(0, 3, 4, 0); next.Margin = new Padding(4, 3, 0, 0);
        previous.Click += (_, _) => SelectRelativeTask(-1); next.Click += (_, _) => SelectRelativeTask(1);
        pager.Controls.Add(previous, 1, 0); pager.Controls.Add(next, 2, 0); grid.Controls.Add(pager, 0, 5);
        card.Controls.Add(grid); return card;
    }

    private Control BuildConfigCard()
    {
        var card = CardPanel();
        var grid = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(28, 14, 28, 35), ColumnCount = 1, RowCount = 11 };
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 42)); grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 18)); grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 60));
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 18)); grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 74)); grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 18));
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 54)); grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 40)); grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 52)); grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
        grid.Controls.Add(SectionTitle("②", "基本信息"), 0, 0);
        grid.Controls.Add(FieldLabel("APP 名称"), 0, 1);
        var nameRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0) };
        nameRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); nameRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 128));
        appName.ReadOnly = autoNameCheck.Checked;
        Control nameShell = TextInputShell(appName); nameShell.Dock = DockStyle.Top; nameShell.Height = 38; nameShell.Margin = new Padding(0, 5, 8, 0);
        autoNameCheck.Margin = new Padding(0, 14, 0, 0);
        nameRow.Controls.Add(nameShell, 0, 0); nameRow.Controls.Add(autoNameCheck, 1, 0); grid.Controls.Add(nameRow, 0, 2);
        grid.Controls.Add(FieldLabel("品牌"), 0, 3);
        var brands = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0) };
        brands.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50)); brands.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        rugoneCard.Margin = new Padding(0, 5, 8, 0); ulefoneCard.Margin = new Padding(8, 5, 0, 0);
        brands.Controls.Add(rugoneCard, 0, 0); brands.Controls.Add(ulefoneCard, 1, 0); grid.Controls.Add(brands, 0, 4);
        brands.Layout += (_, _) =>
        {
            int cardHeight = Math.Min(46, Math.Max(30, brands.ClientSize.Height - 12));
            rugoneCard.MaximumSize = new Size(0, cardHeight);
            ulefoneCard.MaximumSize = new Size(0, cardHeight);
        };
        grid.Controls.Add(FieldLabel("输出目录"), 0, 5);
        grid.Controls.Add(PathInputWithButton(outputPath, "更改", "\uE8B7", SelectOutput), 0, 6);
        var advanced = ModernButton("高级设置", Color.White, Color.FromArgb(53, 65, 82), "\uE70D");
        advanced.Dock = DockStyle.Fill; advanced.Margin = new Padding(0, 4, 0, 4);
        advanced.Click += (_, _) => MessageBox.Show("当前默认配置：沉浸式全屏、保持常亮、图片完整显示。", "高级设置", MessageBoxButtons.OK, MessageBoxIcon.Information);
        grid.Controls.Add(advanced, 0, 7);
        validationSummary.Visible = false; packagePreview.Visible = false; selectedPathLabel.Visible = false;
        buildButton.Dock = DockStyle.Fill; buildButton.Margin = new Padding(0, 4, 0, 3); grid.Controls.Add(buildButton, 0, 9);
        grid.Controls.Add(new Label { Text = "平板支持 180° 翻转  ·  手机锁定竖屏", ForeColor = Color.FromArgb(104, 112, 125), AutoSize = false, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter }, 0, 10);
        card.Controls.Add(grid); return card;
    }

    private Control BuildRightColumn()
    {
        return BuildPreviewCard();
    }

    private Control BuildPreviewCard()
    {
        var card = CardPanel();
        var grid = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(26, 20, 26, 18), ColumnCount = 1, RowCount = 2 };
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 64)); grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var header = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 1, Margin = new Padding(0) };
        previewHeaderLayout = header;
        header.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 42)); header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 250)); header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 42));
        previewTitleLabel.Anchor = AnchorStyles.Left;
        header.Controls.Add(previewTitleLabel, 0, 0);
        var previous = ModernButton("", Color.FromArgb(248, 250, 252), Color.FromArgb(53, 65, 82), "\uE76B"); var next = ModernButton("", Color.FromArgb(248, 250, 252), Color.FromArgb(53, 65, 82), "\uE76C");
        previewPreviousButton = previous;
        previewNextButton = next;
        previous.Dock = next.Dock = DockStyle.Fill; previous.Margin = new Padding(0, 8, 6, 8); next.Margin = new Padding(6, 8, 0, 8);
        previous.Click += (_, _) => SelectRelativeTask(-1); next.Click += (_, _) => SelectRelativeTask(1);
        var pickerShell = new FluentInput { Dock = DockStyle.Fill, Padding = new Padding(10, 9, 8, 7), Margin = new Padding(0, 8, 0, 8), BackColor = Color.White }; pickerShell.Controls.Add(previewPicker);
        header.Controls.Add(previous, 1, 0); header.Controls.Add(pickerShell, 2, 0); header.Controls.Add(next, 3, 0); grid.Controls.Add(header, 0, 0);
        preview.Dock = DockStyle.Fill; preview.Margin = new Padding(0); grid.Controls.Add(preview, 0, 1);
        card.Controls.Add(grid); return card;
    }

    private Control BuildProductionBar()
    {
        var card = CardPanel();
        var bar = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 1, Padding = new Padding(20, 14, 20, 14), BackColor = Color.White };
        productionBarLayout = bar;
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 560));
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 190));
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 250));

        var output = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2, Margin = new Padding(0) };
        output.RowStyles.Add(new RowStyle(SizeType.Absolute, 28)); output.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        output.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 84)); output.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        var outputLabel = FieldLabel("输出目录");
        output.Controls.Add(outputLabel, 0, 0);
        output.SetColumnSpan(outputLabel, 2);
        var pathRow = PathInputWithButton(outputPath, "更改", "\uE8B7", SelectOutput);
        pathRow.Dock = DockStyle.Fill; pathRow.Margin = new Padding(0);
        output.Controls.Add(pathRow, 0, 1); output.SetColumnSpan(pathRow, 2);
        bar.Controls.Add(output, 0, 0);

        var readiness = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2, Margin = new Padding(22, 0, 12, 0) };
        readinessPanel = readiness;
        readiness.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 36)); readiness.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        readiness.RowStyles.Add(new RowStyle(SizeType.Percent, 52)); readiness.RowStyles.Add(new RowStyle(SizeType.Percent, 48));
        var readyMark = new Label { Text = "✓", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, ForeColor = Color.FromArgb(25, 145, 75), Font = new Font("Segoe UI", 16F, FontStyle.Bold) };
        readySummaryLabel.Anchor = AnchorStyles.Left | AnchorStyles.Bottom; readyDetailsLabel.Anchor = AnchorStyles.Left | AnchorStyles.Top;
        readiness.Controls.Add(readyMark, 0, 0); readiness.SetRowSpan(readyMark, 2);
        readiness.Controls.Add(readySummaryLabel, 1, 0); readiness.Controls.Add(readyDetailsLabel, 1, 1);
        var statusHost = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Margin = new Padding(0) };
        statusHost.Controls.Add(buildProgress);
        statusHost.Controls.Add(readiness);
        bar.Controls.Add(statusHost, 1, 0);

        var previewSelected = ModernButton("预览 APK", Color.White, Color.FromArgb(53, 65, 82), "\uE768");
        previewSelectedButton = previewSelected;
        previewSelected.Dock = DockStyle.Top; previewSelected.Height = 56; previewSelected.Margin = new Padding(8, 0, 8, 0); previewSelected.Click += (_, _) => preview.Focus();
        bar.Controls.Add(previewSelected, 2, 0);
        var buildArea = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = new Padding(12, 0, 0, 0) };
        buildArea.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); buildArea.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        buildButton.Dock = DockStyle.Top; buildButton.Height = 56; buildButton.Margin = new Padding(0);
        buildArea.Controls.Add(buildButton, 0, 0);
        buildArea.Controls.Add(orientationHintLabel, 0, 1);
        bar.Controls.Add(buildArea, 3, 0);
        card.Controls.Add(bar);
        return card;
    }

    private Control BuildLogCard()
    {
        var card = CardPanel();
        var grid = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(16, 17, 16, 16), ColumnCount = 1, RowCount = 4 };
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 38)); grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 1)); grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        grid.Controls.Add(new Label { Text = "生成日志", Font = new Font("Segoe UI", 11F, FontStyle.Bold), ForeColor = Color.FromArgb(25, 30, 38), AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
        grid.Controls.Add(buildTimeline, 0, 1);
        grid.Controls.Add(new Panel { Dock = DockStyle.Fill, BackColor = Color.FromArgb(230, 233, 238), Margin = new Padding(0) }, 0, 2);
        var actions = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, Margin = new Padding(0) };
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); actions.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 184)); actions.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
        openFolderButton.Text = "打开输出目录"; openFolderButton.BackColor = Color.White; openFolderButton.ForeColor = Color.FromArgb(53, 65, 82);
        openFolderButton.Font = new Font("Microsoft YaHei UI", 8.5F, FontStyle.Bold);
        installApkButton.Font = new Font("Microsoft YaHei UI", 8.5F, FontStyle.Bold);
        openFolderButton.Dock = DockStyle.Fill; openFolderButton.Margin = new Padding(0, 6, 8, 0); installApkButton.Dock = DockStyle.Fill; installApkButton.Margin = new Padding(8, 6, 0, 0); installApkButton.Enabled = false;
        actions.Controls.Add(openFolderButton, 1, 0); actions.Controls.Add(installApkButton, 2, 0); grid.Controls.Add(actions, 0, 3);
        card.Controls.Add(grid); return card;
    }

    private static Control SectionTitle(string number, string title)
    {
        var panel = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };
        panel.Controls.Add(new StepBadge { Text = number, Location = new Point(0, 4), Size = new Size(26, 26) });
        panel.Controls.Add(new Label { Text = title, AutoSize = true, Font = new Font("Microsoft YaHei UI", 11F, FontStyle.Bold), ForeColor = Color.FromArgb(31, 39, 51), Location = new Point(38, 5) });
        return panel;
    }

    private static Panel CardPanel() => new FluentCard { Dock = DockStyle.Fill, Padding = new Padding(1) };
    private static Label FieldLabel(string text) => new() { Text = text, AutoSize = false, Dock = DockStyle.Fill, ForeColor = Color.FromArgb(38, 47, 61), Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Bold), TextAlign = ContentAlignment.MiddleLeft };
    private static TextBox ModernTextBox(bool readOnly) => new() { ReadOnly = readOnly, Multiline = readOnly, WordWrap = readOnly, ScrollBars = ScrollBars.None, BorderStyle = BorderStyle.None, Font = new Font("Segoe UI", 10.5F), BackColor = Color.FromArgb(247, 248, 250), Dock = DockStyle.Fill, Margin = new Padding(0) };
    private static Button ModernButton(string text, Color back, Color fore, string glyph = "")
    {
        var button = new FluentButton
        {
            Text = text,
            IconGlyph = glyph,
            BackColor = back,
            ForeColor = fore,
            Font = new Font("Microsoft YaHei UI", 10F, FontStyle.Bold),
            Cursor = Cursors.Hand,
            AccessibleName = string.IsNullOrWhiteSpace(text) ? "导航" : text,
            Padding = new Padding(0)
        };
        button.FlatAppearance.MouseOverBackColor = back.GetBrightness() > 0.7F ? Color.FromArgb(237, 244, 251) : Color.FromArgb(22, 116, 211);
        button.FlatAppearance.MouseDownBackColor = back.GetBrightness() > 0.7F ? Color.FromArgb(218, 232, 245) : Color.FromArgb(0, 88, 168);
        return button;
    }

    private static Control TextInputShell(TextBox input)
    {
        var shell = new FluentInput { Dock = DockStyle.Fill, Padding = new Padding(9, 6, 9, 5), Margin = new Padding(0, 2, 0, 3) };
        input.Dock = DockStyle.Fill; shell.Controls.Add(input); return shell;
    }

    private static Control InputWithButton(Control input, string text, string glyph, EventHandler click)
    {
        var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0) };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 132));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var shell = TextInputShell((TextBox)input); shell.Margin = new Padding(0, 3, 8, 5);
        var button = ModernButton(text, Color.FromArgb(232, 240, 248), Color.FromArgb(0, 94, 184), glyph); button.Dock = DockStyle.Fill; button.Margin = new Padding(0, 3, 0, 5); button.Click += click;
        grid.Controls.Add(shell, 0, 0); grid.Controls.Add(button, 1, 0); return grid;
    }

    private static Control PathInputWithButton(TextBox input, string text, string glyph, EventHandler click, Control? helper = null)
    {
        input.Font = new Font("Segoe UI", 9.5F);
        var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0) };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 98));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var shell = TextInputShell(input);
        shell.Dock = DockStyle.Top;
        shell.Height = 40;
        shell.Margin = new Padding(0, 4, 7, 0);
        grid.Controls.Add(shell, 0, 0);
        if (helper is not null)
        {
            helper.Visible = false;
        }
        var button = ModernButton(text, Color.FromArgb(232, 240, 248), Color.FromArgb(0, 94, 184), glyph); button.Dock = DockStyle.Top; button.Height = 40; button.Margin = new Padding(0, 4, 0, 0);
        button.Click += click;
        grid.Controls.Add(button, 1, 0);
        return grid;
    }

    private void SelectBrand(string brand, bool automatic = false)
    {
        if (!automatic && detectedBrand is not null && !string.Equals(detectedBrand, brand, StringComparison.OrdinalIgnoreCase))
        {
            MessageBox.Show($"当前图片文件名识别为 {detectedBrand} 品牌。\n请使用与产品图片一致的品牌图标。", "品牌不匹配", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        selectedBrand = brand;
        if (!syncingItem && activeItemIndex >= 0 && activeItemIndex < batchItems.Count)
        {
            batchItems[activeItemIndex].Brand = brand;
            batchItems[activeItemIndex].BuildState = string.Empty;
            syncingItem = true;
            taskGrid.Rows[activeItemIndex].Cells["Brand"].Value = brand;
            syncingItem = false;
        }
        ulefoneCard.Selected = brand == "Ulefone";
        rugoneCard.Selected = brand == "RugOne";
        UpdatePreviewIdentity();
        UpdateTaskStatuses();
        UpdateValidation();
    }

    private void UpdatePreviewIdentity()
    {
        previewIdentity.AppName = string.IsNullOrWhiteSpace(appName.Text) ? "未命名 APP" : appName.Text.Trim();
        previewIdentity.Logo = selectedBrand == "RugOne" ? rugoneCard.Logo : ulefoneCard.Logo;
        previewIdentity.Invalidate();
    }

    private void SelectImage(object? sender, EventArgs e)
    {
        if (isBuilding) return;
        using var dialog = new OpenFileDialog
        {
            Filter = "图片文件|*.jpg;*.jpeg;*.png|JPEG|*.jpg;*.jpeg|PNG|*.png",
            Multiselect = true,
            Title = "选择一张或多张产品图片"
        };
        if (dialog.ShowDialog() != DialogResult.OK) return;
        ImportFiles(dialog.FileNames);
    }

    private void SelectImageFolder(object? sender, EventArgs e)
    {
        if (isBuilding) return;
        using var dialog = new FolderBrowserDialog { Description = "选择包含产品图片的文件夹", UseDescriptionForTitle = true };
        if (dialog.ShowDialog() != DialogResult.OK) return;
        string[] files = Directory.EnumerateFiles(dialog.SelectedPath, "*.*", SearchOption.TopDirectoryOnly)
            .Where(file => new[] { ".jpg", ".jpeg", ".png" }.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase))
            .OrderBy(file => file, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        if (files.Length == 0)
        {
            MessageBox.Show("该文件夹中没有找到 JPG、JPEG 或 PNG 图片。", "没有可导入的图片", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        ImportFiles(files);
    }

    private void ImportFiles(IEnumerable<string> files)
    {
        var loaded = new List<BatchItem>();
        var invalid = new List<string>();
        var existing = batchItems.Select(item => item.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (string file in files.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (existing.Contains(file)) continue;
            try
            {
                using var source = Image.FromFile(file);
                string? brand = DetectBrandFromFile(file);
                loaded.Add(new BatchItem(file, ProductNameFromFile(file), brand ?? "Ulefone", brand, source.Width, source.Height));
                existing.Add(file);
            }
            catch { invalid.Add(Path.GetFileName(file)); }
        }
        if (loaded.Count == 0)
        {
            string message = invalid.Count > 0 ? "所选文件无法读取，请重新选择 JPG、JPEG 或 PNG 图片。" : "所选图片已经在任务列表中。";
            MessageBox.Show(message, "没有新增任务", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        int firstNewIndex = batchItems.Count;
        batchItems.AddRange(loaded);
        RefreshTaskGrid(firstNewIndex);
        resultPanel.Visible = false;
        if (invalid.Count > 0)
            MessageBox.Show($"已新增 {loaded.Count} 个任务，另有 {invalid.Count} 个文件无法读取：\n{string.Join("\n", invalid.Take(6))}", "部分图片未导入", MessageBoxButtons.OK, MessageBoxIcon.Information);
        UpdateValidation();
    }

    private void RefreshTaskGrid(int selectedIndex = -1)
    {
        syncingItem = true;
        taskGrid.Rows.Clear();
        foreach (Image thumbnail in taskThumbnails) thumbnail.Dispose();
        taskThumbnails.Clear();
        previewPicker.Items.Clear();
        for (int index = 0; index < batchItems.Count; index++)
        {
            BatchItem item = batchItems[index];
            Image thumbnail = CreateTaskThumbnail(item.Path);
            taskThumbnails.Add(thumbnail);
            taskGrid.Rows.Add(item.Include, index + 1, thumbnail, item.Name, item.Brand, item.IsTablet ? "横屏" : "竖屏", ItemStatus(item));
            taskGrid.Rows[index].Cells["Thumbnail"].ToolTipText = item.Path;
            taskGrid.Rows[index].Cells["Name"].ToolTipText = Path.GetFileName(item.Path);
            previewPicker.Items.Add(item.Name);
        }
        taskCountLabel.Text = $"{batchItems.Count} 张";
        selectedCountLabel.Text = $"已选 {batchItems.Count(item => item.Include)}";
        taskGrid.ClearSelection();
        if (batchItems.Count > 0)
        {
            int target = selectedIndex < 0 ? Math.Min(Math.Max(activeItemIndex, 0), batchItems.Count - 1) : Math.Min(selectedIndex, batchItems.Count - 1);
            taskGrid.Rows[target].Selected = true;
            taskGrid.CurrentCell = taskGrid.Rows[target].Cells["Name"];
            previewPicker.SelectedIndex = target;
            activeItemIndex = target;
        }
        syncingItem = false;
        if (batchItems.Count > 0) ShowSelectedImage(activeItemIndex); else ResetEmptyState();
    }

    private static Image CreateTaskThumbnail(string path)
    {
        var thumbnail = new Bitmap(96, 58, PixelFormat.Format32bppPArgb);
        using Graphics graphics = Graphics.FromImage(thumbnail);
        graphics.Clear(Color.White);
        graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
        graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
        try
        {
            using Image source = Image.FromFile(path);
            float scale = Math.Min(92F / source.Width, 54F / source.Height);
            int width = Math.Max(1, (int)Math.Round(source.Width * scale));
            int height = Math.Max(1, (int)Math.Round(source.Height * scale));
            graphics.DrawImage(source, (96 - width) / 2, (58 - height) / 2, width, height);
        }
        catch
        {
            using var pen = new Pen(Color.FromArgb(196, 202, 211), 1.5F);
            graphics.DrawRectangle(pen, 15, 10, 66, 38);
        }
        return thumbnail;
    }

    private void SelectActiveTaskFromGrid()
    {
        if (syncingItem || taskGrid.CurrentRow is null) return;
        int index = taskGrid.CurrentRow.Index;
        if (index >= 0 && index < batchItems.Count) ShowSelectedImage(index);
    }

    private void UpdateItemFromGrid(int rowIndex, int columnIndex)
    {
        if (syncingItem || rowIndex < 0 || rowIndex >= batchItems.Count || columnIndex < 0) return;
        BatchItem item = batchItems[rowIndex];
        string column = taskGrid.Columns[columnIndex].Name;
        if (column == "Include") item.Include = Convert.ToBoolean(taskGrid.Rows[rowIndex].Cells[columnIndex].Value ?? false);
        if (column == "Name") item.Name = Convert.ToString(taskGrid.Rows[rowIndex].Cells[columnIndex].Value)?.Trim() ?? string.Empty;
        if (column == "Brand") item.Brand = Convert.ToString(taskGrid.Rows[rowIndex].Cells[columnIndex].Value) ?? "Ulefone";
        if (column is "Include" or "Name" or "Brand") item.BuildState = string.Empty;
        if (column == "Name")
        {
            syncingItem = true;
            previewPicker.Items[rowIndex] = item.Name;
            previewPicker.SelectedIndex = activeItemIndex;
            syncingItem = false;
        }
        if (rowIndex == activeItemIndex) ShowSelectedImage(rowIndex);
        UpdateTaskStatuses();
        UpdateValidation();
    }

    private void FormatTaskCell(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.RowIndex < 0 || taskGrid.Columns[e.ColumnIndex].Name != "Status") return;
        string value = Convert.ToString(e.Value) ?? string.Empty;
        DataGridViewCellStyle style = e.CellStyle ?? taskGrid.DefaultCellStyle;
        style.ForeColor = value == "就绪" || value == "成功" ? Color.FromArgb(24, 150, 78)
            : value == "生成中" || value == "等待" ? Color.FromArgb(0, 90, 158)
            : value == "未选择" ? Color.FromArgb(145, 151, 160) : Color.FromArgb(166, 80, 35);
        style.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold);
    }

    private string ItemStatus(BatchItem item)
    {
        if (!string.IsNullOrWhiteSpace(item.BuildState)) return item.BuildState;
        if (!item.Include) return "未选择";
        if (!File.Exists(item.Path)) return "图片缺失";
        if (string.IsNullOrWhiteSpace(item.Name)) return "需命名";
        if (item.DetectedBrand is not null && !string.Equals(item.DetectedBrand, item.Brand, StringComparison.OrdinalIgnoreCase)) return "品牌不符";
        if (batchItems.Count(other => other.Include && string.Equals(other.Name, item.Name, StringComparison.OrdinalIgnoreCase)) > 1) return "名称重复";
        return "就绪";
    }

    private void UpdateTaskStatuses()
    {
        if (taskGrid.Rows.Count != batchItems.Count) return;
        syncingItem = true;
        for (int index = 0; index < batchItems.Count; index++) taskGrid.Rows[index].Cells["Status"].Value = ItemStatus(batchItems[index]);
        syncingItem = false;
        taskGrid.Invalidate();
    }

    private void ShowSelectedImage(int index)
    {
        if (index < 0 || index >= batchItems.Count) return;
        SetEditorEnabled(true);
        activeItemIndex = index;
        BatchItem item = batchItems[index];
        syncingItem = true;
        imagePath.Text = item.Path;
        selectedPathLabel.Text = item.Path;
        appName.Text = item.Name;
        previewPicker.SelectedIndex = index;
        previewTitleLabel.Text = "设备预览";
        editorTitleLabel.Text = "编辑产品";
        detectedBrand = item.DetectedBrand;
        selectedBrand = item.Brand;
        ulefoneCard.Selected = item.Brand == "Ulefone";
        rugoneCard.Selected = item.Brand == "RugOne";
        try
        {
            using var source = Image.FromFile(item.Path);
            preview.ProductImage?.Dispose();
            preview.ProductImage = new Bitmap(source);
            preview.IsTablet = item.IsTablet;
        }
        catch { preview.ProductImage?.Dispose(); preview.ProductImage = null; }
        imageInfo.Text = $"当前 {index + 1}/{batchItems.Count} · {item.Width} × {item.Height} · {(item.IsTablet ? "横屏平板" : "竖屏手机")} · 双击名称可修改";
        UpdateOrientationButtons(item.IsTablet);
        syncingItem = false;
        preview.Invalidate();
        UpdatePreviewIdentity();
        UpdateValidation();
    }

    private void SetOrientation(bool isTablet)
    {
        if (activeItemIndex < 0 || activeItemIndex >= batchItems.Count || isBuilding) return;
        BatchItem item = batchItems[activeItemIndex];
        item.IsTablet = isTablet;
        item.BuildState = string.Empty;
        taskGrid.Rows[activeItemIndex].Cells["Direction"].Value = isTablet ? "横屏" : "竖屏";
        preview.IsTablet = isTablet;
        imageInfo.Text = $"当前 {activeItemIndex + 1}/{batchItems.Count} · {item.Width} × {item.Height} · {(isTablet ? "横屏平板" : "竖屏手机")} · 已手动设置";
        UpdateOrientationButtons(isTablet);
        preview.Invalidate();
        UpdateTaskStatuses();
        UpdateValidation();
    }

    private void UpdateOrientationButtons(bool isTablet)
    {
        landscapeButton.BackColor = isTablet ? Color.FromArgb(232, 240, 248) : Color.White;
        landscapeButton.ForeColor = isTablet ? Color.FromArgb(0, 103, 192) : Color.FromArgb(53, 65, 82);
        portraitButton.BackColor = isTablet ? Color.White : Color.FromArgb(232, 240, 248);
        portraitButton.ForeColor = isTablet ? Color.FromArgb(53, 65, 82) : Color.FromArgb(0, 103, 192);
    }

    private void SelectTask(int index)
    {
        if (index < 0 || index >= batchItems.Count) return;
        syncingItem = true;
        taskGrid.ClearSelection();
        taskGrid.Rows[index].Selected = true;
        taskGrid.CurrentCell = taskGrid.Rows[index].Cells["Name"];
        previewPicker.SelectedIndex = index;
        syncingItem = false;
        ShowSelectedImage(index);
    }

    private void SelectRelativeTask(int delta)
    {
        if (batchItems.Count == 0) return;
        int next = activeItemIndex < 0 ? 0 : (activeItemIndex + delta + batchItems.Count) % batchItems.Count;
        SelectTask(next);
    }

    private void UpdateActiveItemName()
    {
        if (syncingItem || activeItemIndex < 0 || activeItemIndex >= batchItems.Count) return;
        int index = activeItemIndex;
        batchItems[index].Name = appName.Text.Trim();
        batchItems[index].BuildState = string.Empty;
        syncingItem = true;
        taskGrid.Rows[index].Cells["Name"].Value = batchItems[index].Name;
        previewPicker.Items[index] = batchItems[index].Name;
        syncingItem = false;
        UpdateTaskStatuses();
    }

    private void ResetProductName(object? sender, EventArgs e)
    {
        if (!File.Exists(imagePath.Text)) return;
        appName.Text = ProductNameFromFile(imagePath.Text);
    }

    private void RemoveSelectedTasks(object? sender, EventArgs e)
    {
        if (isBuilding) return;
        var indexes = taskGrid.SelectedRows.Cast<DataGridViewRow>().Select(row => row.Index).Where(index => index >= 0 && index < batchItems.Count).Distinct().OrderByDescending(index => index).ToList();
        if (indexes.Count == 0 && activeItemIndex >= 0) indexes.Add(activeItemIndex);
        if (indexes.Count == 0) return;
        int next = Math.Max(0, indexes.Min() - 1);
        foreach (int index in indexes) batchItems.RemoveAt(index);
        RefreshTaskGrid(next);
        resultPanel.Visible = false;
        UpdateValidation();
    }

    private void ClearTasks(object? sender, EventArgs e)
    {
        if (isBuilding) return;
        if (batchItems.Count == 0) return;
        batchItems.Clear();
        RefreshTaskGrid();
        resultPanel.Visible = false;
        UpdateValidation();
    }

    private void ResetEmptyState()
    {
        activeItemIndex = -1;
        syncingItem = true;
        imagePath.Clear(); appName.Clear(); selectedPathLabel.Text = "选择产品后在这里显示完整图片路径";
        previewTitleLabel.Text = "设备预览"; editorTitleLabel.Text = "编辑产品";
        previewPicker.Items.Clear(); previewPicker.SelectedIndex = -1;
        imageInfo.Text = "尚未选择图片 · 支持多选、文件夹导入和拖放";
        detectedBrand = null; selectedBrand = "Ulefone";
        preview.ProductImage?.Dispose(); preview.ProductImage = null; preview.IsTablet = false;
        UpdateOrientationButtons(false);
        SetEditorEnabled(false);
        syncingItem = false;
        preview.Invalidate(); UpdatePreviewIdentity();
    }

    private void SetEditorEnabled(bool enabled)
    {
        appName.Enabled = enabled;
        autoNameCheck.Enabled = enabled;
        rugoneCard.Enabled = enabled;
        ulefoneCard.Enabled = enabled;
        landscapeButton.Enabled = enabled;
        portraitButton.Enabled = enabled;
    }

    private void OnFilesDragEnter(object? sender, DragEventArgs e)
    {
        if (e.Data?.GetDataPresent(DataFormats.FileDrop) == true) e.Effect = DragDropEffects.Copy;
    }

    private void OnFilesDropped(object? sender, DragEventArgs e)
    {
        if (isBuilding) return;
        if (e.Data?.GetData(DataFormats.FileDrop) is not string[] paths) return;
        var files = new List<string>();
        foreach (string path in paths)
        {
            if (File.Exists(path)) files.Add(path);
            else if (Directory.Exists(path)) files.AddRange(Directory.EnumerateFiles(path, "*.*", SearchOption.TopDirectoryOnly));
        }
        ImportFiles(files.Where(file => new[] { ".jpg", ".jpeg", ".png" }.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase)));
    }

    private void SelectOutput(object? sender, EventArgs e) { using var dialog = new FolderBrowserDialog { SelectedPath = outputPath.Text }; if (dialog.ShowDialog() == DialogResult.OK) outputPath.Text = dialog.SelectedPath; }

    private async Task BuildApkAsync()
    {
        if (!ValidateInputs(out string validationError)) { MessageBox.Show(validationError, "请完成生成前检查", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
        if (!ValidateBuildResources(out string resourceError)) { MessageBox.Show(resourceError, "生成工具不完整", MessageBoxButtons.OK, MessageBoxIcon.Error); return; }
        List<BatchItem> items = batchItems.Where(item => item.Include).Select(item => item.Clone()).ToList();
        string selectedOutput = outputPath.Text;
        buildButton.Enabled = false; isBuilding = true; taskGrid.Enabled = false; resultPanel.Visible = false; log.Clear();
        StartBuildProgress(items);
        workflowSteps.CurrentStep = 3;
        buildTimeline.Reset();
        buildTimeline.SetStep(0, TimelineState.Success, DateTime.Now.ToString("HH:mm:ss"));
        buildTimeline.SetStep(1, TimelineState.Success, DateTime.Now.ToString("HH:mm:ss"));
        buildTimeline.SetStep(2, TimelineState.Success, DateTime.Now.ToString("HH:mm:ss"));
        buildTimeline.SetStep(3, TimelineState.Active, DateTime.Now.ToString("HH:mm:ss"));
        foreach (BatchItem item in batchItems) item.BuildState = item.Include ? "等待" : string.Empty;
        UpdateTaskStatuses();
        Append(items.Count == 1 ? $"正在准备生成 {items[0].Name}…" : $"已加入 {items.Count} 个任务，开始批量生成 APK…");
        var completed = new List<string>();
        var failures = new List<string>();
        try
        {
            for (int index = 0; index < items.Count; index++)
            {
                BatchItem item = items[index];
                buildProgressCurrentName = item.Name;
                currentTaskStartedAt = buildStopwatch.Elapsed;
                RefreshBuildProgress();
                buildButton.Text = items.Count == 1 ? "正在生成…" : $"正在生成 {index + 1}/{items.Count}…";
                SetBuildState(item.Path, "生成中");
                Append($"\r\n[{index + 1}/{items.Count}] {item.Name}");
                try
                {
                    string result = await Task.Run(() => Build(item.Name, item.Path, item.Brand, selectedOutput, item.IsTablet));
                    completed.Add(result);
                    SetBuildState(item.Path, "成功");
                }
                catch (Exception ex)
                {
                    failures.Add($"{item.Name}：{ex.Message}");
                    SetBuildState(item.Path, "失败");
                    Append($"生成失败：{item.Name}\r\n{ex.Message}");
                }
                finally
                {
                    buildProgressCompleted = index + 1;
                    double actualAverage = buildStopwatch.Elapsed.TotalSeconds / Math.Max(1, buildProgressCompleted);
                    estimatedSecondsPerItem = Math.Max(5D, actualAverage);
                    buildProgressCurrentName = index + 1 < items.Count ? items[index + 1].Name : "正在完成最后检查";
                    currentTaskStartedAt = buildStopwatch.Elapsed;
                    RefreshBuildProgress();
                }
            }

            if (completed.Count > 0) ShowBuildResult(completed, failures, selectedOutput);
            if (completed.Count > 0)
            {
                buildTimeline.SetStep(3, TimelineState.Success, DateTime.Now.ToString("HH:mm:ss"));
                buildTimeline.SetStep(4, TimelineState.Success, DateTime.Now.ToString("HH:mm:ss"));
                buildTimeline.SetStep(5, failures.Count == 0 ? TimelineState.Success : TimelineState.Warning, DateTime.Now.ToString("HH:mm:ss"));
            }
            else buildTimeline.SetStep(3, TimelineState.Failed, DateTime.Now.ToString("HH:mm:ss"));
            if (failures.Count > 0)
                MessageBox.Show($"批量任务已完成：成功 {completed.Count} 个，失败 {failures.Count} 个。\n\n{string.Join("\n", failures.Take(5))}", "批量生成结果", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            isBuilding = false;
            taskGrid.Enabled = true;
            FinishBuildProgress(completed.Count, failures.Count);
            UpdateValidation();
        }
    }

    private void StartBuildProgress(IReadOnlyList<BatchItem> items)
    {
        buildProgressTotal = Math.Max(1, items.Count);
        buildProgressCompleted = 0;
        buildProgressCurrentName = items.Count > 0 ? items[0].Name : "准备构建";
        estimatedSecondsPerItem = 45D;
        currentTaskStartedAt = TimeSpan.Zero;
        buildStopwatch.Restart();
        if (readinessPanel is not null) readinessPanel.Visible = false;
        buildProgress.Visible = true;
        buildProgress.BringToFront();
        buildProgressTimer.Start();
        RefreshBuildProgress();
    }

    private void RefreshBuildProgress()
    {
        if (!isBuilding || buildProgressTotal <= 0) return;
        double currentElapsed = Math.Max(0D, (buildStopwatch.Elapsed - currentTaskStartedAt).TotalSeconds);
        double currentFraction = buildProgressCompleted >= buildProgressTotal
            ? 0D
            : Math.Min(0.92D, currentElapsed / Math.Max(1D, estimatedSecondsPerItem));
        double progress = Math.Min(99D, (buildProgressCompleted + currentFraction) / buildProgressTotal * 100D);
        int currentNumber = Math.Min(buildProgressTotal, buildProgressCompleted + 1);
        double remaining = buildProgressCompleted >= buildProgressTotal
            ? 0D
            : Math.Max(0D, estimatedSecondsPerItem - currentElapsed) + Math.Max(0, buildProgressTotal - buildProgressCompleted - 1) * estimatedSecondsPerItem;
        string title = $"正在生成 {currentNumber}/{buildProgressTotal}  ·  {buildProgressCurrentName}";
        string detail = $"{Math.Round(progress):0}%  ·  已用 {FormatDuration(buildStopwatch.Elapsed)}  ·  预计剩余 {FormatDuration(TimeSpan.FromSeconds(remaining))}";
        buildProgress.SetProgress((int)Math.Round(progress), title, detail, false);
    }

    private void FinishBuildProgress(int succeeded, int failed)
    {
        buildProgressTimer.Stop();
        buildStopwatch.Stop();
        string title = failed == 0 ? $"生成完成  ·  {succeeded} 个 APK" : $"任务完成  ·  成功 {succeeded}  失败 {failed}";
        string detail = $"总用时 {FormatDuration(buildStopwatch.Elapsed)}  ·  剩余 00:00";
        buildProgress.SetProgress(100, title, detail, failed > 0);
        buildProgress.Visible = true;
        if (readinessPanel is not null) readinessPanel.Visible = false;
    }

    private static string FormatDuration(TimeSpan duration)
    {
        int totalSeconds = Math.Max(0, (int)Math.Ceiling(duration.TotalSeconds));
        return totalSeconds >= 3600
            ? $"{totalSeconds / 3600:00}:{totalSeconds % 3600 / 60:00}:{totalSeconds % 60:00}"
            : $"{totalSeconds / 60:00}:{totalSeconds % 60:00}";
    }

    private void SetBuildState(string path, string state)
    {
        int index = batchItems.FindIndex(item => string.Equals(item.Path, path, StringComparison.OrdinalIgnoreCase));
        if (index < 0) return;
        batchItems[index].BuildState = state;
        UpdateTaskStatuses();
    }

    private string Build(string name, string selectedImage, string selectedBrand, string selectedOutput, bool isTablet)
    {
        string root = AppContext.BaseDirectory, template = Path.Combine(root, "template"), tools = Path.Combine(root, "android-tools"), logo = Path.Combine(root, "logos", selectedBrand + ".png");
        RequireDirectory(template, "模板"); RequireDirectory(tools, "Android 编译工具"); if (!File.Exists(logo)) throw new FileNotFoundException("找不到品牌 LOGO。", logo);
        string work = Path.Combine(Path.GetTempPath(), "UlefoneApkBuilder", Guid.NewGuid().ToString("N")); Directory.CreateDirectory(work); CopyDirectory(template, work);
        string screenOrientation = isTablet ? "sensorLandscape" : "portrait";
        string appId = CreateApplicationId(selectedBrand, name);
        Replace(Path.Combine(work, "app", "build.gradle.kts"), ("__APPLICATION_ID__", appId), ("__ORIENTATION__", screenOrientation), ("__VERSION_CODE__", "1"), ("__VERSION_NAME__", "1.0"));
        Replace(Path.Combine(work, "app", "src", "main", "java", "com", "ulefone", "retailshowcase", "MainActivity.java"), ("__KEEP_AWAKE__", "getWindow().addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON);"), ("__BACKGROUND_COLOR__", "0xFFFFFFFFL"), ("__SCALE_TYPE__", "FIT_CENTER"), ("__IMMERSIVE_FLAGS__", "FLAGS"));
        string values = Path.Combine(work, "app", "src", "main", "res", "values"); Directory.CreateDirectory(values); File.WriteAllText(Path.Combine(values, "strings.xml"), $"<?xml version=\"1.0\" encoding=\"utf-8\"?><resources><string name=\"app_name\">{System.Security.SecurityElement.Escape(name)}</string></resources>", new UTF8Encoding(false));
        string drawable = Path.Combine(work, "app", "src", "main", "res", "drawable-nodpi"); Directory.CreateDirectory(drawable); File.Copy(selectedImage, Path.Combine(drawable, "showcase" + Path.GetExtension(selectedImage).ToLowerInvariant()), true); File.Copy(logo, Path.Combine(drawable, "app_icon.png"), true);
        string javaHome = Directory.GetDirectories(Path.Combine(tools, "jdk")).First(), sdk = Path.Combine(tools, "sdk"), gradleHome = Directory.GetDirectories(Path.Combine(tools, "gradle")).First(), gradleUserHome = Path.Combine(tools, "gradle-home");
        string java = Path.Combine(javaHome, "bin", "java.exe");
        string gradleClasspath = Directory.GetFiles(Path.Combine(gradleHome, "lib"), "gradle-gradle-cli-main-*.jar").Single();
        string gradleAgent = Directory.GetFiles(Path.Combine(gradleHome, "lib", "agents"), "gradle-instrumentation-agent-*.jar").Single();
        Append($"正在生成：{name}\r\n品牌：{selectedBrand}\r\n方向：{(screenOrientation == "sensorLandscape" ? "平板横屏（支持 180° 翻转）" : "手机竖屏")}\r\n包名：{appId}");
        var psi = new ProcessStartInfo(java) { WorkingDirectory = work, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
        string[] javaArguments =
        [
            "--add-opens=java.base/java.util=ALL-UNNAMED",
            "--add-opens=java.base/java.lang=ALL-UNNAMED",
            "--add-opens=java.base/java.lang.invoke=ALL-UNNAMED",
            "--add-opens=java.prefs/java.util.prefs=ALL-UNNAMED",
            "--add-exports=jdk.compiler/com.sun.tools.javac.api=ALL-UNNAMED",
            "--add-exports=jdk.compiler/com.sun.tools.javac.util=ALL-UNNAMED",
            "--add-opens=java.base/java.nio.charset=ALL-UNNAMED",
            "--add-opens=java.base/java.net=ALL-UNNAMED",
            "--add-opens=java.base/java.util.concurrent.atomic=ALL-UNNAMED",
            "-Xmx2048m", "-Dfile.encoding=UTF-8", "-Duser.country=US", "-Duser.language=en", "-Duser.variant",
            $"-javaagent:{gradleAgent}", "-Dorg.gradle.appname=gradle", "-classpath", gradleClasspath,
            "org.gradle.launcher.GradleMain", "--offline", "--no-daemon", "assembleRelease"
        ];
        foreach (string argument in javaArguments) psi.ArgumentList.Add(argument);
        psi.Environment["JAVA_HOME"] = javaHome; psi.Environment["ANDROID_HOME"] = sdk; psi.Environment["ANDROID_SDK_ROOT"] = sdk; psi.Environment["GRADLE_USER_HOME"] = gradleUserHome; psi.Environment["ULEFONE_MAVEN_REPO"] = Path.Combine(tools, "maven-repo");
        int exitCode = -1;
        string lastBuildOutput = string.Empty;
        const int maxAttempts = 3;
        for (int attempt = 1; attempt <= maxAttempts; attempt++)
        {
            var buildLines = new System.Collections.Generic.List<string>();
            using var process = Process.Start(psi) ?? throw new InvalidOperationException("无法启动 Android 构建工具。");
            void Capture(string? line)
            {
                if (line is null) return;
                lock (buildLines) buildLines.Add(line);
                AppendBuildLine(line);
            }
            process.OutputDataReceived += (_, e) => Capture(e.Data); process.ErrorDataReceived += (_, e) => Capture(e.Data);
            process.BeginOutputReadLine(); process.BeginErrorReadLine(); process.WaitForExit(); process.WaitForExit();
            exitCode = process.ExitCode;
            lock (buildLines) lastBuildOutput = string.Join(Environment.NewLine, buildLines.TakeLast(18));
            if (exitCode == 0) break;
            if (attempt < maxAttempts)
            {
                Append($"第 {attempt} 次构建未完成，稍后自动重试（{attempt + 1}/{maxAttempts}）…");
                System.Threading.Thread.Sleep(900 * attempt);
            }
        }
        if (exitCode != 0) { Append(lastBuildOutput); throw new InvalidOperationException("构建失败，已自动重试 2 次。请查看生成状态中的详细日志。"); }
        string apk = Directory.GetFiles(Path.Combine(work, "app", "build", "outputs", "apk"), "*-release.apk", SearchOption.AllDirectories).Single(); Directory.CreateDirectory(selectedOutput); string destination = Path.Combine(selectedOutput, name + ".apk"); File.Copy(apk, destination, true); Append("生成成功：" + destination); return destination;
    }

    private void Append(string message) { if (InvokeRequired) BeginInvoke(() => Append(message)); else log.AppendText(message + Environment.NewLine); }
    private void AppendBuildLine(string message)
    {
        if (message.Contains("BUILD SUCCESSFUL", StringComparison.OrdinalIgnoreCase) || message.Contains("BUILD FAILED", StringComparison.OrdinalIgnoreCase) || message.Contains("error", StringComparison.OrdinalIgnoreCase) || message.StartsWith("FAILURE", StringComparison.OrdinalIgnoreCase)) Append(message.Trim());
    }
    private static string ProductNameFromFile(string file)
    {
        string name = Path.GetFileNameWithoutExtension(file).Trim();
        name = Regex.Replace(name, @"^\s*\d+\s*[\.．、_-]\s*", "");
        name = Regex.Replace(name, @"^(Ulefone|Uleofne|Ulefoen|RugOne)[\s_-]+", "", RegexOptions.IgnoreCase);
        name = Regex.Replace(name, @"(?:\s*[-_—–]\s*|\s+)[\[（(]?\s*\d{3,5}\s*[xX×✕＊*]\s*\d{3,5}\s*[\]）)]?\s*$", "", RegexOptions.IgnoreCase);
        name = Regex.Replace(name, @"\s{2,}", " ");
        return name.Trim(' ', '-', '_', '—', '–');
    }
    private static string? DetectBrandFromFile(string file)
    {
        string rawName = Path.GetFileNameWithoutExtension(file).Trim();
        rawName = Regex.Replace(rawName, @"^\s*\d+\s*[\.．、_-]\s*", "");
        if (Regex.IsMatch(rawName, @"^RugOne(?:[\s_-]|$)", RegexOptions.IgnoreCase)) return "RugOne";
        if (Regex.IsMatch(rawName, @"^(?:Ulefone|Uleofne|Ulefoen)(?:[\s_-]|$)", RegexOptions.IgnoreCase)) return "Ulefone";

        string productName = ProductNameFromFile(file);
        if (Regex.IsMatch(productName, @"^Xever(?:[\s_-]|$)", RegexOptions.IgnoreCase)) return "RugOne";
        if (Regex.IsMatch(productName, @"^(?:Armor|RugKing|Note|Tab)(?:[\s_-]|$)", RegexOptions.IgnoreCase)) return "Ulefone";
        return null;
    }
    private static string CreateApplicationId(string brand, string name)
    {
        string idBrand = brand.ToLowerInvariant();
        string hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(idBrand + ":" + name.Trim()))).ToLowerInvariant()[..12];
        return $"com.{idBrand}.showcase.p{hash}";
    }
    private bool ValidateInputs(out string error)
    {
        if (batchItems.Count == 0) { error = "请选择一张或多张产品图片。"; return false; }
        List<BatchItem> selectedItems = batchItems.Where(item => item.Include).ToList();
        if (selectedItems.Count == 0) { error = "请至少勾选一个需要生成的产品。"; return false; }
        foreach (BatchItem item in selectedItems)
        {
            if (!File.Exists(item.Path)) { error = $"找不到图片：{Path.GetFileName(item.Path)}"; return false; }
            string extension = Path.GetExtension(item.Path);
            if (!new[] { ".jpg", ".jpeg", ".png" }.Contains(extension, StringComparer.OrdinalIgnoreCase)) { error = "产品图片仅支持 JPG、JPEG 或 PNG 格式。"; return false; }
            if (item.Name.Length == 0) { error = $"请为 {Path.GetFileName(item.Path)} 输入 APP 名称。"; return false; }
            if (item.Name.Length > 80) { error = $"{item.Name} 的名称超过 80 个字符。"; return false; }
            if (item.Name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) { error = $"{item.Name} 包含 Windows 文件名不支持的字符。"; return false; }
            if (item.DetectedBrand is not null && !string.Equals(item.DetectedBrand, item.Brand, StringComparison.OrdinalIgnoreCase)) { error = $"{item.Name} 识别为 {item.DetectedBrand}，当前品牌选择不一致。"; return false; }
        }
        string? duplicate = selectedItems.GroupBy(item => item.Name, StringComparer.OrdinalIgnoreCase).FirstOrDefault(group => group.Count() > 1)?.Key;
        if (duplicate is not null) { error = $"APP 名称“{duplicate}”重复，请切换图片后修改名称。"; return false; }
        if (string.IsNullOrWhiteSpace(outputPath.Text) || !Path.IsPathRooted(outputPath.Text)) { error = "请选择有效的 APK 输出目录。"; return false; }
        error = string.Empty; return true;
    }
    private bool ValidateBuildResources(out string error)
    {
        string root = AppContext.BaseDirectory;
        string[] paths = [Path.Combine(root, "template"), Path.Combine(root, "android-tools"), Path.Combine(root, "logos")];
        if (paths.Any(path => !Directory.Exists(path))) { error = "程序运行目录缺少 template、android-tools 或 logos 资源，请使用完整发布包。"; return false; }
        foreach (string brand in batchItems.Where(item => item.Include).Select(item => item.Brand).Distinct(StringComparer.OrdinalIgnoreCase))
            if (!File.Exists(Path.Combine(root, "logos", brand + ".png"))) { error = $"缺少 {brand} 品牌图标文件。"; return false; }
        error = string.Empty; return true;
    }
    private void UpdateValidation()
    {
        if (buildButton is null) return;
        bool ready = ValidateInputs(out string error);
        int selectedCount = batchItems.Count(item => item.Include);
        int readyCount = batchItems.Count(item => item.Include && ItemStatus(item) == "就绪");
        int issueCount = Math.Max(0, selectedCount - readyCount);
        selectedCountLabel.Text = $"已选 {selectedCount}";
        readySummaryLabel.Text = ready ? $"{selectedCount} 项已就绪" : (batchItems.Count == 0 ? "尚未导入产品" : "有项目需要处理");
        readyDetailsLabel.Text = batchItems.Count == 0 ? "导入图片后即可开始配置" : $"就绪 {readyCount} · 修正 {issueCount}";
        buildButton.Enabled = ready && !isBuilding;
        bool hasItems = batchItems.Count > 0;
        previewPicker.Enabled = hasItems;
        if (previewPreviousButton is not null) previewPreviousButton.Enabled = hasItems;
        if (previewNextButton is not null) previewNextButton.Enabled = hasItems;
        if (previewSelectedButton is not null) previewSelectedButton.Enabled = hasItems;
        if (!isBuilding) buildButton.Text = selectedCount > 1 ? $"生成 {selectedCount} 个 APK" : "生成 APK";
        validationSummary.Text = ready
            ? (selectedCount > 1 ? $"✓ 已选择 {selectedCount} 个产品，将输出 {selectedCount} 个 APK" : "✓ 图片、名称、品牌、方向与输出目录均已就绪")
            : "还需完成：" + error;
        validationSummary.ForeColor = ready ? Color.FromArgb(30, 122, 64) : Color.FromArgb(122, 111, 88);
        string name = appName.Text.Trim();
        packagePreview.Text = name.Length == 0 ? "选择图片后将自动生成独立包名" : (batchItems.Count > 1 ? $"当前：{name}  ·  " : "独立包名  ") + CreateApplicationId(selectedBrand, name);
        if (!isBuilding) workflowSteps.CurrentStep = 1;
    }
    private void ShowBuildResult(List<string> apkPaths, List<string> failures, string selectedOutput)
    {
        lastBuiltIsDirectory = apkPaths.Count > 1;
        lastBuiltPath = lastBuiltIsDirectory ? selectedOutput : apkPaths[0];
        resultPath.Text = failures.Count == 0
            ? (apkPaths.Count == 1 ? "✓ 生成完成  ·  " + apkPaths[0] : $"✓ 已生成 {apkPaths.Count} 个 APK  ·  {selectedOutput}")
            : $"已生成 {apkPaths.Count} 个，失败 {failures.Count} 个  ·  {selectedOutput}";
        resultPanel.Visible = true;
    }
    private void OpenBuildResult()
    {
        if (lastBuiltPath is null) return;
        if (lastBuiltIsDirectory)
        {
            if (Directory.Exists(lastBuiltPath)) Process.Start(new ProcessStartInfo(lastBuiltPath) { UseShellExecute = true });
            return;
        }
        if (File.Exists(lastBuiltPath)) Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{lastBuiltPath}\"") { UseShellExecute = true });
    }
    private void CopyBuildResultPath()
    {
        if (lastBuiltPath is null) return;
        Clipboard.SetText(lastBuiltPath); resultPath.Text = "✓ 已复制路径  ·  " + lastBuiltPath;
    }
    private static void Replace(string file, params (string Key, string Value)[] values) { string text = File.ReadAllText(file); foreach (var value in values) text = text.Replace(value.Key, value.Value); File.WriteAllText(file, text, new UTF8Encoding(false)); }
    private static void RequireDirectory(string path, string name) { if (!Directory.Exists(path)) throw new DirectoryNotFoundException($"找不到{name}：{path}"); }
    private static void CopyDirectory(string source, string target) { Directory.CreateDirectory(target); foreach (string file in Directory.GetFiles(source)) File.Copy(file, Path.Combine(target, Path.GetFileName(file)), true); foreach (string directory in Directory.GetDirectories(source)) CopyDirectory(directory, Path.Combine(target, Path.GetFileName(directory))); }

    private sealed class BatchItem
    {
        public string Path { get; }
        public string Name { get; set; }
        public string Brand { get; set; }
        public string? DetectedBrand { get; }
        public int Width { get; }
        public int Height { get; }
        public bool IsTablet { get; set; }
        public bool Include { get; set; } = true;
        public string BuildState { get; set; } = string.Empty;

        public BatchItem(string path, string name, string brand, string? detectedBrand, int width, int height)
        {
            Path = path;
            Name = name;
            Brand = brand;
            DetectedBrand = detectedBrand;
            Width = width;
            Height = height;
            IsTablet = width > height;
        }

        public BatchItem Clone() => new(Path, Name, Brand, DetectedBrand, Width, Height) { Include = Include, BuildState = BuildState, IsTablet = IsTablet };
    }
}

internal sealed class BrandCard : Panel
{
    private bool selected;
    public Image? Logo { get; }
    public bool Selected { get => selected; set { selected = value; Invalidate(); } }
    public event Action? Clicked;

    public BrandCard(string name, string logoPath, Color accent)
    {
        Dock = DockStyle.Fill; Cursor = Cursors.Hand; BackColor = Color.White;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        if (File.Exists(logoPath)) { using var source = Image.FromFile(logoPath); Logo = TrimWhitespace(source); }
        var nameLabel = new Label
        {
            Text = name,
            AutoSize = false,
            BackColor = Color.Transparent,
            ForeColor = Color.FromArgb(55, 65, 81),
            Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            Dock = DockStyle.None,
            Padding = new Padding(name == "Ulefone" ? 64 : 58, 0, 2, 0),
            AutoEllipsis = true,
            Cursor = Cursors.Hand
        };
        void LayoutNameLabel() => nameLabel.Bounds = new Rectangle(0, Math.Max(0, (Height - 34) / 2), Math.Max(1, Width), 34);
        LayoutNameLabel();
        Resize += (_, _) => LayoutNameLabel();
        Controls.Add(nameLabel);
        MouseClick += (_, _) => Clicked?.Invoke();
        foreach (Control child in Controls) child.MouseClick += (_, _) => Clicked?.Invoke();
        Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle surfaceBounds = new(2, 2, Math.Max(1, Width - 5), Math.Max(1, Height - 5));
            int radius = Math.Min(16, Math.Max(8, surfaceBounds.Height / 4));
            using var surface = new SolidBrush(!Enabled ? Color.FromArgb(244, 245, 247) : Selected ? Color.FromArgb(232, 240, 248) : Color.FromArgb(247, 247, 247));
            e.Graphics.FillRoundedRectangle(surface, surfaceBounds, radius);
            if (Enabled && Selected) { using var border = new Pen(accent, 2F); e.Graphics.DrawRoundedRectangle(border, surfaceBounds, radius); }
            int tileHeight = Math.Min(42, Math.Max(22, surfaceBounds.Height - 10));
            bool wideLogo = Logo is not null && Logo.Width > Logo.Height * 2;
            int tileWidth = wideLogo ? Math.Min(52, Math.Max(44, surfaceBounds.Width / 3)) : tileHeight;
            Rectangle tile = new(surfaceBounds.X + 8, surfaceBounds.Y + (surfaceBounds.Height - tileHeight) / 2, tileWidth, tileHeight);
            using (var tileBrush = new SolidBrush(name == "RugOne" ? Color.FromArgb(255, 113, 0) : Color.White)) e.Graphics.FillRoundedRectangle(tileBrush, tile, 10);
            if (Logo is not null) DrawImageContain(e.Graphics, Logo, Rectangle.Inflate(tile, -5, -5));
            if (Enabled && Selected) { using var brush = new SolidBrush(accent); e.Graphics.FillEllipse(brush, surfaceBounds.Right - 14, surfaceBounds.Y + 6, 8, 8); }
        };
    }

    protected override void OnPaintBackground(PaintEventArgs e) => e.Graphics.Clear(Parent?.BackColor ?? Color.White);

    private static void DrawImageContain(Graphics g, Image image, Rectangle box)
    {
        float ratio = Math.Min((float)box.Width / image.Width, (float)box.Height / image.Height); int width = (int)(image.Width * ratio), height = (int)(image.Height * ratio);
        g.DrawImage(image, box.X + (box.Width - width) / 2, box.Y + (box.Height - height) / 2, width, height);
    }

    private static Bitmap TrimWhitespace(Image source)
    {
        using var bitmap = new Bitmap(source);
        int left = bitmap.Width, top = bitmap.Height, right = -1, bottom = -1;
        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                Color pixel = bitmap.GetPixel(x, y);
                if (pixel.A <= 12 || (pixel.R >= 245 && pixel.G >= 245 && pixel.B >= 245)) continue;
                left = Math.Min(left, x); top = Math.Min(top, y); right = Math.Max(right, x); bottom = Math.Max(bottom, y);
            }
        }
        if (right < left || bottom < top) return new Bitmap(source);
        int padX = Math.Max(2, (right - left + 1) / 20), padY = Math.Max(2, (bottom - top + 1) / 20);
        Rectangle crop = Rectangle.FromLTRB(Math.Max(0, left - padX), Math.Max(0, top - padY), Math.Min(bitmap.Width, right + padX + 1), Math.Min(bitmap.Height, bottom + padY + 1));
        return bitmap.Clone(crop, PixelFormat.Format32bppArgb);
    }
}

internal sealed class FinalIdentity : Control
{
    public Image? Logo { get; set; }
    public string AppName { get; set; } = "未命名 APP";

    public FinalIdentity()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        Rectangle surface = new(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
        using (var background = new SolidBrush(Color.FromArgb(246, 248, 250)))
            e.Graphics.FillRoundedRectangle(background, surface, 14);

        bool wideLogo = Logo is not null && Logo.Width > Logo.Height * 2;
        int tileHeight = Math.Max(32, Math.Min(42, Height - 12));
        int tileWidth = wideLogo ? Math.Min(66, Math.Max(48, tileHeight + 22)) : tileHeight;
        Rectangle logoTile = new(8, (Height - tileHeight) / 2, tileWidth, tileHeight);
        using (var tile = new SolidBrush(Color.White))
            e.Graphics.FillRoundedRectangle(tile, logoTile, 10);
        if (Logo is not null)
            DrawImageContain(e.Graphics, Logo, Rectangle.Inflate(logoTile, -5, -5));

        Rectangle nameArea = new(logoTile.Right + 10, 0, Math.Max(1, Width - logoTile.Right - 18), Height);
        using var nameFont = new Font("Microsoft YaHei UI", 11F, FontStyle.Bold);
        TextRenderer.DrawText(e.Graphics, AppName, nameFont, nameArea, Color.FromArgb(32, 32, 32), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
    }

    private static void DrawImageContain(Graphics g, Image image, Rectangle box)
    {
        float ratio = Math.Min((float)box.Width / image.Width, (float)box.Height / image.Height);
        int width = Math.Max(1, (int)Math.Round(image.Width * ratio));
        int height = Math.Max(1, (int)Math.Round(image.Height * ratio));
        g.DrawImage(image, box.X + (box.Width - width) / 2, box.Y + (box.Height - height) / 2, width, height);
    }
}

internal sealed class DevicePreview : Control
{
    public Image? ProductImage { get; set; }
    public bool IsTablet { get; set; }

    public DevicePreview()
    {
        BackColor = Color.FromArgb(247, 248, 250);
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        e.Graphics.Clear(Color.White); e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var surface = new SolidBrush(Color.White); e.Graphics.FillRoundedRectangle(surface, new Rectangle(0, 0, Width - 1, Height - 1), 16);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e); e.Graphics.SmoothingMode = SmoothingMode.AntiAlias; e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
        Rectangle area = ClientRectangle;
        area.Inflate(-12, -2);
        area.Offset(0, 6);
        area.Height = Math.Max(1, area.Height - 6);
        Rectangle deviceArea = area;

        float screenRatio = ProductImage is null
            ? (IsTablet ? 1.60F : 0.47F)
            : (float)ProductImage.Width / ProductImage.Height;
        int bezel = IsTablet ? 13 : 10;
        int maxScreenWidth = Math.Max(1, deviceArea.Width - 20 - bezel * 2);
        int maxScreenHeight = Math.Max(1, deviceArea.Height - bezel * 2);
        int screenWidth = maxScreenWidth;
        int screenHeight = Math.Max(1, (int)Math.Round(screenWidth / screenRatio));
        if (screenHeight > maxScreenHeight)
        {
            screenHeight = maxScreenHeight;
            screenWidth = Math.Max(1, (int)Math.Round(screenHeight * screenRatio));
        }
        int deviceWidth = screenWidth + bezel * 2, deviceHeight = screenHeight + bezel * 2;
        Rectangle device = new(deviceArea.X + (deviceArea.Width - deviceWidth) / 2, deviceArea.Y + (deviceArea.Height - deviceHeight) / 2, deviceWidth, deviceHeight);
        using var shadow = new SolidBrush(Color.FromArgb(28, 0, 0, 0)); e.Graphics.FillRoundedRectangle(shadow, new Rectangle(device.X + 7, device.Y + 9, device.Width, device.Height), IsTablet ? 24 : 34);
        using var frame = new SolidBrush(Color.FromArgb(25, 28, 33)); e.Graphics.FillRoundedRectangle(frame, device, IsTablet ? 22 : 32);
        Rectangle screen = Rectangle.Inflate(device, -bezel, -bezel); using var white = new SolidBrush(Color.White); e.Graphics.FillRoundedRectangle(white, screen, IsTablet ? 12 : 23);
        Region oldClip = e.Graphics.Clip; using var screenPath = RoundedPath(screen, IsTablet ? 12 : 23); e.Graphics.SetClip(screenPath);
        if (ProductImage is not null) e.Graphics.DrawImage(ProductImage, screen); else
        {
            using var placeholder = new SolidBrush(Color.FromArgb(247, 249, 252));
            e.Graphics.FillRectangle(placeholder, screen);

            int tileSize = Math.Min(72, Math.Max(52, screen.Width / 3));
            Rectangle iconTile = new(screen.X + (screen.Width - tileSize) / 2, screen.Y + screen.Height / 2 - 96, tileSize, tileSize);
            using (var tileBrush = new SolidBrush(Color.FromArgb(229, 241, 252)))
                e.Graphics.FillRoundedRectangle(tileBrush, iconTile, Math.Min(20, tileSize / 3));
            using (var iconFont = new Font("Segoe Fluent Icons", Math.Max(24F, tileSize * 0.42F), FontStyle.Regular, GraphicsUnit.Point))
                TextRenderer.DrawText(e.Graphics, "\uE91B", iconFont, iconTile, Color.FromArgb(0, 103, 192), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);

            using var titleFont = new Font("Microsoft YaHei UI", 12F, FontStyle.Bold);
            using var detailFont = new Font("Microsoft YaHei UI", 9.5F);
            Rectangle titleArea = new(screen.X + 16, iconTile.Bottom + 18, Math.Max(1, screen.Width - 32), 30);
            Rectangle detailArea = new(screen.X + 16, titleArea.Bottom + 2, Math.Max(1, screen.Width - 32), 48);
            TextRenderer.DrawText(e.Graphics, "选择产品图片", titleFont, titleArea, Color.FromArgb(42, 53, 69), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(e.Graphics, "图片将按设备比例完整预览", detailFont, detailArea, Color.FromArgb(104, 116, 133), TextFormatFlags.HorizontalCenter | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis);
        }
        e.Graphics.Clip = oldClip;
        if (IsTablet)
        {
            using var tabletCamera = new SolidBrush(Color.FromArgb(55, 60, 67));
            e.Graphics.FillEllipse(tabletCamera, device.X + device.Width / 2 - 3, device.Y + 4, 6, 6);
        }
        else
        {
            int holeSize = Math.Max(8, Math.Min(12, screen.Width / 22));
            Rectangle hole = new(screen.X + screen.Width / 2 - holeSize / 2, screen.Y + 8, holeSize, holeSize);
            using var holeBrush = new SolidBrush(Color.FromArgb(10, 13, 16));
            using var lensBrush = new SolidBrush(Color.FromArgb(38, 75, 88));
            e.Graphics.FillEllipse(holeBrush, hole);
            int lensSize = Math.Max(2, holeSize / 3);
            e.Graphics.FillEllipse(lensBrush, hole.X + holeSize / 2 - lensSize / 2, hole.Y + 2, lensSize, lensSize);
        }
    }

    private static GraphicsPath RoundedPath(Rectangle rectangle, int radius) { var path = new GraphicsPath(); int d = radius * 2; path.AddArc(rectangle.X, rectangle.Y, d, d, 180, 90); path.AddArc(rectangle.Right - d, rectangle.Y, d, d, 270, 90); path.AddArc(rectangle.Right - d, rectangle.Bottom - d, d, d, 0, 90); path.AddArc(rectangle.X, rectangle.Bottom - d, d, d, 90, 90); path.CloseFigure(); return path; }
}

internal sealed class StepBadge : Control
{
    public StepBadge()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        Rectangle circle = new(2, 2, Math.Max(1, Width - 5), Math.Max(1, Height - 5));
        using var pen = new Pen(Color.FromArgb(139, 149, 162), 1.4F);
        e.Graphics.DrawEllipse(pen, circle);
        using var font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
        TextRenderer.DrawText(e.Graphics, Text, font, circle, Color.FromArgb(91, 101, 116), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
    }
}

internal sealed class StepIndicator : Control
{
    private int currentStep = 1;
    public int CurrentStep { get => currentStep; set { currentStep = Math.Clamp(value, 1, 3); Invalidate(); } }

    public StepIndicator()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        string[] labels = ["图片导入", "配置信息", "生成 APK"];
        int centerY = Height / 2, circleSize = 28;
        int[] blockPositions = [0, (int)(Width * 0.33F), (int)(Width * 0.65F)];
        using var labelFont = new Font("Microsoft YaHei UI", 10F, FontStyle.Bold);
        for (int index = 0; index < 3; index++)
        {
            int blockX = blockPositions[index];
            Rectangle circle = new(blockX + 5, centerY - circleSize / 2, circleSize, circleSize);
            bool active = index + 1 == CurrentStep;
            bool complete = index + 1 < CurrentStep;
            Color accent = Color.FromArgb(0, 103, 204);
            using (var fill = new SolidBrush(active || complete ? accent : Color.FromArgb(252, 253, 255))) e.Graphics.FillEllipse(fill, circle);
            using (var border = new Pen(active || complete ? accent : Color.FromArgb(151, 159, 171), 1.5F)) e.Graphics.DrawEllipse(border, circle);
            TextRenderer.DrawText(e.Graphics, complete ? "✓" : (index + 1).ToString(), labelFont, circle, active || complete ? Color.White : Color.FromArgb(92, 101, 115), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            int nextBlockX = index < 2 ? blockPositions[index + 1] : Width;
            Rectangle labelArea = new(circle.Right + 8, 0, Math.Max(60, nextBlockX - circle.Right - 22), Height);
            TextRenderer.DrawText(e.Graphics, labels[index], labelFont, labelArea, active ? accent : Color.FromArgb(65, 73, 86), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            if (index < 2)
            {
                int lineEnd = nextBlockX - 8;
                int lineStart = lineEnd - 20;
                using var line = new Pen(Color.FromArgb(184, 190, 199), 1.3F);
                e.Graphics.DrawLine(line, lineStart, centerY, lineEnd, centerY);
            }
        }
    }
}

internal sealed class DropZonePanel : Panel
{
    private bool hovered;
    public DropZonePanel()
    {
        Cursor = Cursors.Hand; BackColor = Color.White; TabStop = true; AccessibleRole = AccessibleRole.PushButton; AccessibleName = "拖放或选择产品图片";
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
    }
    protected override void OnMouseEnter(EventArgs e) { hovered = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hovered = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode is Keys.Enter or Keys.Space) { OnClick(EventArgs.Empty); e.Handled = true; } base.OnKeyDown(e); }
    protected override void OnPaintBackground(PaintEventArgs e)
    {
        e.Graphics.Clear(Color.White); e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        Rectangle box = new(1, 1, Math.Max(1, Width - 3), Math.Max(1, Height - 3));
        using var fill = new SolidBrush(hovered ? Color.FromArgb(245, 250, 255) : Color.White); e.Graphics.FillRoundedRectangle(fill, box, 10);
        using var border = new Pen(hovered ? Color.FromArgb(0, 103, 204) : Color.FromArgb(207, 214, 224), 1.4F) { DashStyle = DashStyle.Dash };
        e.Graphics.DrawRoundedRectangle(border, box, 10);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e); Color accent = Color.FromArgb(0, 103, 204);
        using var iconFont = new Font("Segoe Fluent Icons", 30F, FontStyle.Regular);
        using var titleFont = new Font("Microsoft YaHei UI", 11.5F, FontStyle.Bold);
        using var subFont = new Font("Microsoft YaHei UI", 9F);
        TextRenderer.DrawText(e.Graphics, "\uE91B", iconFont, new Rectangle(0, 12, Width, 38), accent, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        TextRenderer.DrawText(e.Graphics, "拖拽图片到这里", titleFont, new Rectangle(0, 54, Width, 26), Color.FromArgb(43, 51, 63), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        TextRenderer.DrawText(e.Graphics, "支持 JPG / PNG，推荐 1080×2352 或更高分辨率", subFont, new Rectangle(8, 82, Width - 16, 22), Color.FromArgb(135, 144, 157), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
    }
}

internal enum TimelineState { Pending, Active, Success, Warning, Failed }

internal sealed class BuildProgressView : Control
{
    private int progress;
    private string title = "等待生成";
    private string detail = "0%  ·  预计剩余 --:--";
    private bool warning;

    public BuildProgressView()
    {
        BackColor = Color.White;
        AccessibleRole = AccessibleRole.ProgressBar;
        AccessibleName = "APK 生成进度";
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
    }

    public void SetProgress(int value, string heading, string description, bool hasWarning)
    {
        progress = Math.Clamp(value, 0, 100);
        title = heading;
        detail = description;
        warning = hasWarning;
        AccessibleDescription = $"{title}，{detail}";
        Invalidate();
    }

    protected override void OnPaintBackground(PaintEventArgs e) => e.Graphics.Clear(Color.White);

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        Color accent = warning ? Color.FromArgb(214, 136, 21) : Color.FromArgb(0, 103, 204);
        using var titleFont = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Bold);
        using var detailFont = new Font("Segoe UI", 8.5F);
        Rectangle titleArea = new(8, 7, Math.Max(1, Width - 16), 25);
        Rectangle detailArea = new(8, 31, Math.Max(1, Width - 16), 22);
        TextRenderer.DrawText(e.Graphics, title, titleFont, titleArea, Color.FromArgb(43, 52, 67), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        TextRenderer.DrawText(e.Graphics, detail, detailFont, detailArea, Color.FromArgb(96, 108, 124), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);

        int barTop = Math.Max(57, Height - 18);
        Rectangle track = new(8, barTop, Math.Max(1, Width - 16), 8);
        using var trackBrush = new SolidBrush(Color.FromArgb(229, 235, 242));
        e.Graphics.FillRoundedRectangle(trackBrush, track, 4);
        if (progress > 0)
        {
            int fillWidth = Math.Max(8, (int)Math.Round(track.Width * progress / 100D));
            Rectangle fill = new(track.X, track.Y, Math.Min(track.Width, fillWidth), track.Height);
            using var fillBrush = new SolidBrush(accent);
            e.Graphics.FillRoundedRectangle(fillBrush, fill, 4);
        }
    }
}

internal sealed class BuildTimeline : Control
{
    private readonly string[] labels = ["读取图片", "创建工程结构", "写入资源文件", "打包 APK", "签名 APK", "生成完成"];
    private readonly TimelineState[] states = new TimelineState[6];
    private readonly string[] times = ["等待中", "等待中", "等待中", "等待中", "等待中", "等待中"];

    public BuildTimeline()
    {
        BackColor = Color.White;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
    }
    public void Reset() { Array.Fill(states, TimelineState.Pending); for (int i = 0; i < times.Length; i++) times[i] = "等待中"; Invalidate(); }
    public void SetStep(int index, TimelineState state, string? time = null) { if (index < 0 || index >= states.Length) return; states[index] = state; times[index] = time ?? (state == TimelineState.Pending ? "等待中" : DateTime.Now.ToString("HH:mm:ss")); Invalidate(); }
    protected override void OnPaintBackground(PaintEventArgs e) => e.Graphics.Clear(Color.White);
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        int rowHeight = Math.Max(25, Height / labels.Length);
        using var font = new Font("Microsoft YaHei UI", 9.5F);
        using var timeFont = new Font("Segoe UI", 8.5F);
        for (int index = 0; index < labels.Length; index++)
        {
            int y = index * rowHeight + rowHeight / 2;
            Color color = states[index] switch { TimelineState.Success => Color.FromArgb(20, 156, 79), TimelineState.Active => Color.FromArgb(0, 103, 204), TimelineState.Warning => Color.FromArgb(214, 136, 21), TimelineState.Failed => Color.FromArgb(198, 48, 55), _ => Color.FromArgb(183, 190, 199) };
            using var brush = new SolidBrush(color); e.Graphics.FillEllipse(brush, 2, y - 6, 12, 12);
            string mark = states[index] == TimelineState.Success ? "✓" : states[index] == TimelineState.Failed ? "×" : states[index] == TimelineState.Active ? "•" : "−";
            using var markFont = new Font("Segoe UI", 7.5F, FontStyle.Bold);
            TextRenderer.DrawText(e.Graphics, mark, markFont, new Rectangle(2, y - 7, 12, 14), Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            TextRenderer.DrawText(e.Graphics, labels[index], font, new Rectangle(24, y - rowHeight / 2, Math.Max(80, Width - 160), rowHeight), Color.FromArgb(56, 64, 77), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            TextRenderer.DrawText(e.Graphics, times[index], timeFont, new Rectangle(Math.Max(100, Width - 118), y - rowHeight / 2, 112, rowHeight), states[index] == TimelineState.Pending ? Color.FromArgb(157, 164, 174) : Color.FromArgb(110, 119, 132), TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        }
    }
}

internal sealed class FluentCard : Panel
{
    public FluentCard()
    {
        BackColor = Color.White;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
    }
    protected override void OnPaintBackground(PaintEventArgs e)
    {
        e.Graphics.Clear(Color.FromArgb(244, 247, 250));
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        Rectangle bounds = new(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
        using var fill = new SolidBrush(Color.White);
        using var border = new Pen(Color.FromArgb(229, 233, 239), 1F);
        e.Graphics.FillRoundedRectangle(fill, bounds, 16);
        e.Graphics.DrawRoundedRectangle(border, bounds, 16);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
    }
    internal static GraphicsPath MakePath(Rectangle r, int radius) { var path = new GraphicsPath(); int d = radius * 2; path.AddArc(r.X, r.Y, d, d, 180, 90); path.AddArc(r.Right - d, r.Y, d, d, 270, 90); path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); path.AddArc(r.X, r.Bottom - d, d, d, 90, 90); path.CloseFigure(); return path; }
}

internal sealed class FluentInput : Panel
{
    public FluentInput()
    {
        BackColor = Color.FromArgb(246, 246, 246);
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
    }
    protected override void OnPaintBackground(PaintEventArgs e)
    {
        e.Graphics.Clear(Color.White); e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var surface = new SolidBrush(BackColor); e.Graphics.FillRoundedRectangle(surface, new Rectangle(0, 0, Width - 1, Height - 1), 12);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
    }
}

internal sealed class FluentComboBox : ComboBox
{
    private const int WmPaint = 0x000F;

    protected override void WndProc(ref Message message)
    {
        base.WndProc(ref message);
        if (message.Msg != WmPaint || Width < 36 || Height < 18) return;
        using Graphics graphics = CreateGraphics();
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        Rectangle arrowArea = new(Width - 34, 1, 33, Height - 2);
        using var background = new SolidBrush(Enabled ? BackColor : Color.FromArgb(242, 244, 247));
        graphics.FillRectangle(background, arrowArea);
        using var iconFont = new Font("Segoe Fluent Icons", 10.5F, FontStyle.Regular, GraphicsUnit.Point);
        TextRenderer.DrawText(graphics, "\uE70D", iconFont, arrowArea, Enabled ? Color.FromArgb(73, 83, 97) : Color.FromArgb(153, 161, 172),
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        Invalidate();
    }
}

internal sealed class CaptionControlButton : Button
{
    private bool hovered;
    private bool pressed;
    public string IconGlyph { get; set; } = string.Empty;
    public bool Danger { get; set; }

    public CaptionControlButton()
    {
        Text = string.Empty;
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        UseVisualStyleBackColor = false;
        TabStop = false;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
    }

    protected override void OnMouseEnter(EventArgs e) { hovered = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hovered = false; pressed = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { pressed = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnPaintBackground(PaintEventArgs e) => e.Graphics.Clear(Parent?.BackColor ?? BackColor);

    protected override void OnPaint(PaintEventArgs e)
    {
        Color fill = pressed
            ? (Danger ? Color.FromArgb(171, 30, 22) : Color.FromArgb(216, 222, 230))
            : hovered
                ? (Danger ? Color.FromArgb(196, 43, 28) : Color.FromArgb(232, 236, 241))
                : BackColor;
        e.Graphics.Clear(fill);
        Color glyphColor = Danger && hovered ? Color.White : ForeColor;
        using var iconFont = new Font("Segoe Fluent Icons", 11.5F, FontStyle.Regular, GraphicsUnit.Point);
        TextRenderer.DrawText(e.Graphics, IconGlyph, iconFont, ClientRectangle, glyphColor,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
    }
}

internal sealed class FluentButton : Button
{
    private bool hovered;
    private bool pressed;
    public string IconGlyph { get; set; } = string.Empty;

    public FluentButton()
    {
        FlatStyle = FlatStyle.Flat; FlatAppearance.BorderSize = 0; UseVisualStyleBackColor = false;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        FlatAppearance.MouseOverBackColor = Color.FromArgb(24, 115, 204); FlatAppearance.MouseDownBackColor = Color.FromArgb(0, 90, 158);
    }
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); UpdateRoundedRegion(); }
    protected override void OnResize(EventArgs e) { base.OnResize(e); UpdateRoundedRegion(); }
    private void UpdateRoundedRegion()
    {
        if (Width < 3 || Height < 3) return;
        using GraphicsPath path = FluentCard.MakePath(new Rectangle(0, 0, Width - 1, Height - 1), 12);
        Region? previous = Region;
        Region = new Region(path);
        previous?.Dispose();
    }
    protected override void OnMouseEnter(EventArgs e) { hovered = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hovered = false; pressed = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { pressed = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnPaintBackground(PaintEventArgs e) => e.Graphics.Clear(Color.White);
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        Color fill = !Enabled ? Color.FromArgb(238, 240, 243) : pressed ? FlatAppearance.MouseDownBackColor : hovered ? FlatAppearance.MouseOverBackColor : BackColor;
        using var brush = new SolidBrush(fill);
        e.Graphics.FillRoundedRectangle(brush, new Rectangle(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1)), 12);
        if (fill.GetBrightness() > 0.86F)
        {
            using var border = new Pen(Color.FromArgb(216, 222, 230), 1F);
            e.Graphics.DrawRoundedRectangle(border, new Rectangle(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1)), 12);
        }
        Color color = Enabled ? ForeColor : Color.FromArgb(142, 149, 159);
        Rectangle content = Rectangle.Inflate(ClientRectangle, -8, 0);
        if (string.IsNullOrEmpty(IconGlyph))
        {
            TextRenderer.DrawText(e.Graphics, Text, Font, content, color, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            return;
        }
        using var iconFont = new Font("Segoe Fluent Icons", Math.Max(13.5F, Font.Size + 3F), FontStyle.Regular, GraphicsUnit.Point);
        Size iconSize = TextRenderer.MeasureText(e.Graphics, IconGlyph, iconFont, Size.Empty, TextFormatFlags.NoPadding);
        if (string.IsNullOrWhiteSpace(Text))
        {
            TextRenderer.DrawText(e.Graphics, IconGlyph, iconFont, content, color, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            return;
        }
        Size textSize = TextRenderer.MeasureText(e.Graphics, Text, Font, Size.Empty, TextFormatFlags.NoPadding);
        int gap = 7, total = iconSize.Width + gap + textSize.Width, start = content.X + Math.Max(0, (content.Width - total) / 2);
        Rectangle iconBox = new(start, 0, iconSize.Width + 2, Height);
        Rectangle textBox = new(iconBox.Right + gap, 0, Math.Max(1, content.Right - iconBox.Right - gap), Height);
        TextRenderer.DrawText(e.Graphics, IconGlyph, iconFont, iconBox, color, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
        TextRenderer.DrawText(e.Graphics, Text, Font, textBox, color, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
    }
}

internal sealed class FluentActionTile : Panel
{
    private bool hovered;
    private bool pressed;
    private readonly string caption;
    private readonly string glyph;
    private readonly Color normal = Color.FromArgb(232, 240, 248);
    private readonly Color over = Color.FromArgb(218, 232, 245);
    private readonly Color down = Color.FromArgb(199, 224, 244);

    public FluentActionTile(string text, string glyph)
    {
        caption = text;
        this.glyph = glyph;
        Cursor = Cursors.Hand;
        TabStop = true;
        AccessibleRole = AccessibleRole.PushButton;
        AccessibleName = text;
        BackColor = Color.Transparent;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);

        void Enter(object? _, EventArgs __) { hovered = true; Invalidate(); }
        void Leave(object? _, EventArgs __) { hovered = false; pressed = false; Invalidate(); }
        MouseEnter += Enter; MouseLeave += Leave;
    }

    protected override void OnMouseDown(MouseEventArgs e) { pressed = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode is Keys.Enter or Keys.Space) { OnClick(EventArgs.Empty); e.Handled = true; } base.OnKeyDown(e); }
    protected override void OnPaintBackground(PaintEventArgs e)
    {
        e.Graphics.Clear(Color.White);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var brush = new SolidBrush(pressed ? down : hovered ? over : normal);
        e.Graphics.FillRoundedRectangle(brush, new Rectangle(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1)), 12);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        Color color = Color.FromArgb(0, 90, 158);
        using var iconFont = new Font("Segoe Fluent Icons", 13F, FontStyle.Regular, GraphicsUnit.Point);
        using var textFont = new Font("Microsoft YaHei UI", 10F, FontStyle.Bold, GraphicsUnit.Point);
        int top = Math.Max(4, (Height - TextRenderer.MeasureText(caption, textFont).Height) / 2);
        TextRenderer.DrawText(e.Graphics, glyph, iconFont, new Rectangle(12, top, 26, Math.Max(1, Height - top)), color, TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
        TextRenderer.DrawText(e.Graphics, caption, textFont, new Rectangle(44, top, Math.Max(1, Width - 50), Math.Max(1, Height - top)), color, TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
    }
}

internal sealed class FluentAppMark : Control
{
    private static readonly Lazy<Image?> AppIcon = new(LoadAppIcon);

    public FluentAppMark()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        AccessibleName = "Ulefone APK Builder 图标";
        AccessibleRole = AccessibleRole.Graphic;
    }

    protected override void OnPaintBackground(PaintEventArgs e) => e.Graphics.Clear(Color.FromArgb(252, 253, 255));
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        Image? icon = AppIcon.Value;
        if (icon is null) return;

        e.Graphics.CompositingMode = CompositingMode.SourceOver;
        e.Graphics.CompositingQuality = CompositingQuality.HighQuality;
        e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
        e.Graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
        int side = Math.Max(1, Math.Min(Width, Height) - 2);
        Rectangle bounds = new((Width - side) / 2, (Height - side) / 2, side, side);
        e.Graphics.DrawImage(icon, bounds, 0, 0, icon.Width, icon.Height, GraphicsUnit.Pixel);
    }

    private static Image? LoadAppIcon()
    {
        using Stream? stream = typeof(FluentAppMark).Assembly.GetManifestResourceStream("ApkBuilder.AppIcon.png");
        if (stream is null) return null;
        using Image source = Image.FromStream(stream);
        return new Bitmap(source);
    }
}

internal static class GraphicsExtensions
{
    public static void FillRoundedRectangle(this Graphics graphics, Brush brush, Rectangle rectangle, int radius) { using var path = Rounded(rectangle, radius); graphics.FillPath(brush, path); }
    public static void DrawRoundedRectangle(this Graphics graphics, Pen pen, Rectangle rectangle, int radius) { using var path = Rounded(rectangle, radius); graphics.DrawPath(pen, path); }
    private static GraphicsPath Rounded(Rectangle r, int radius) { var path = new GraphicsPath(); int d = radius * 2; path.AddArc(r.X, r.Y, d, d, 180, 90); path.AddArc(r.Right - d, r.Y, d, d, 270, 90); path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); path.AddArc(r.X, r.Bottom - d, d, d, 90, 90); path.CloseFigure(); return path; }
}
