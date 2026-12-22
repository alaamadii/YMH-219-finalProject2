using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using DevExpress.LookAndFeel;
using DevExpress.Utils;
using DevExpress.XtraBars;
using DevExpress.XtraBars.Navigation;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraEditors.Repository;
using DevExpress.XtraGrid;
using DevExpress.XtraTab;
using ProjectBrain.Application.Projects;
using ProjectBrain.Desktop.Ui.Controls;
using ProjectBrain.Desktop.Ui.Theming;

namespace ProjectBrain.Desktop.Ui;

public sealed partial class MainForm : XtraForm
{
    private static readonly string[] AllStatuses = ["All statuses"];
    private static readonly string[] NoMilestone = ["(None)"];
    private static readonly string[] ProjectEvidence = ["(Project)"];
    private readonly DesktopServices services;
    private readonly ComboBoxEdit projectSelector;
    private readonly XtraTabControl tabs;
    private readonly BarManager barManager;
    private readonly Bar statusBar;
    private readonly BarStaticItem statusItem;
    private readonly BarEditItem activityIndicatorItem;
    private readonly BarStaticItem privacyBadgeItem;
    private readonly Dictionary<string, XtraTabPage> pages = new();
    private readonly Dictionary<string, DevExpressNavButton> navigationButtons = new();
    private readonly FlowLayoutPanel navBar = new() { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, Padding = new Padding(6, 0, 0, 0) };
    private readonly LabelControl breadcrumb = new() { AutoSizeMode = LabelAutoSizeMode.None };
    private readonly LabelControl pageHeading = new();
    private readonly LabelControl pageSubtitle = new();
    private readonly PanelControl topBar;
    private readonly PanelControl navBarHost;
    private readonly PanelControl pageBanner;
    private readonly TableLayoutPanel explorerSidebar;
    private readonly Panel explorerHeader;
    private readonly AccordionControl sidebarProjectsAccordion;
    private readonly DevExpressButton topSidebarToggleButton;
    private readonly LabelControl sidebarProjectsCount;
    private readonly LabelControl sidebarObserverStatus;
    private readonly TableLayoutPanel bodyGrid;
    private readonly PanelControl workspace;
    private readonly DevExpressButton refreshButton;
    private readonly DevExpressButton themeToggleButton;
    private readonly DevExpressButton quickNewTaskButton;
    private readonly DevExpressButton sidebarToggleButton;
    private readonly LabelControl brandTitleLabel;
    private readonly LabelControl sidebarExplorerTitle;
    private readonly DevExpressCardPanel observerCard;
    private readonly LabelControl observerTitleLabel;
    private readonly LabelControl observerBodyLabel;
    private readonly Panel dotPanel;
    private bool sidebarCollapsed;
    private IReadOnlyList<ProjectRecord> cachedProjects = [];
    private Guid? selectedProjectId;
    private bool loadingProjects;
    private int projectRefreshVersion;
    private bool renderingPage;

    public Guid? SelectedProjectId => selectedProjectId;
    public string StatusText => statusItem.Caption;

    public MainForm(DesktopServices services)
    {
        this.services = services ?? throw new ArgumentNullException(nameof(services));
        UiTheme.InitializeDevExpress();
        UiTheme.SetTheme(ReadTheme());

        Text = "Project Brain Lite";
        MinimumSize = new Size(980, 660);
        var screen = Screen.FromControl(this).WorkingArea;
        Size = new Size(Math.Min(1440, screen.Width), Math.Min(900, screen.Height));
        StartPosition = FormStartPosition.CenterScreen;
        Font = UiTheme.Body();
        AutoScaleMode = AutoScaleMode.Dpi;
        DoubleBuffered = true;
        BackColor = UiTheme.Canvas;
        Icon = UiTheme.AppIcon();

        Shown += (_, _) => UiTheme.FitWindow(this);
        HandleCreated += (_, _) => UiTheme.ApplyWindowChrome(this);

        // =====================================================================
        // 0. DEVEXPRESS BAR MANAGER & STATUS BAR
        // =====================================================================
        barManager = new BarManager { Form = this };
        var marqueeRepo = new RepositoryItemMarqueeProgressBar
        {
            ShowTitle = false,
            MarqueeAnimationSpeed = 24
        };
        barManager.RepositoryItems.Add(marqueeRepo);

        statusItem = new BarStaticItem { Caption = "Ready" };
        activityIndicatorItem = new BarEditItem
        {
            Edit = marqueeRepo,
            EditWidth = 110,
            Visibility = BarItemVisibility.Never
        };
        privacyBadgeItem = new BarStaticItem
        {
            Caption = "●  Local SQLite  ·  Private && offline",
            Alignment = BarItemLinkAlignment.Right
        };
        barManager.Items.AddRange([statusItem, activityIndicatorItem, privacyBadgeItem]);

        statusBar = new Bar(barManager, "Status bar")
        {
            DockStyle = BarDockStyle.Bottom,
            CanDockStyle = BarCanDockStyle.Bottom
        };
        statusBar.OptionsBar.AllowQuickCustomization = false;
        statusBar.OptionsBar.DrawDragBorder = false;
        statusBar.OptionsBar.DrawSizeGrip = false;
        statusBar.OptionsBar.UseWholeRow = true;
        statusBar.AddItems([statusItem, activityIndicatorItem, privacyBadgeItem]);
        barManager.StatusBar = statusBar;
        barManager.Bars.Add(statusBar);

        // =====================================================================
        // 1. TOP BAR (54px — Coral emblem + PROJECT BRAIN + DevExpress ComboBoxEdit + SimpleButtons)
        // =====================================================================
        topBar = CreateFlatPanel(UiTheme.Header, new Padding(14, 8, 14, 8));
        topBar.Dock = DockStyle.Top;
        topBar.Height = 54;
        topBar.Paint += (_, e) =>
        {
            using var pen = new Pen(UiTheme.Border, 1f);
            e.Graphics.DrawLine(pen, 0, topBar.Height - 1, topBar.Width, topBar.Height - 1);
        };

        var topGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            BackColor = UiTheme.Header,
            Margin = Padding.Empty
        };
        topGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        topGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        topGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        topGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        // Left: Brand + Project selector
        var leftCluster = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = UiTheme.Header,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };

        var brandLogo = new PictureEdit
        {
            Image = UiTheme.BrandEmblem(28),
            Size = new Size(30, 36),
            Margin = new Padding(0, 0, 8, 0),
            AccessibleName = "Project Brain logo"
        };
        brandLogo.Properties.BorderStyle = BorderStyles.NoBorder;
        brandLogo.Properties.SizeMode = PictureSizeMode.Clip;
        brandLogo.Properties.ShowMenu = false;
        brandLogo.Properties.ReadOnly = true;
        brandLogo.Properties.Appearance.BackColor = UiTheme.Header;
        brandLogo.Properties.Appearance.Options.UseBackColor = true;
        brandLogo.Properties.AppearanceReadOnly.BackColor = UiTheme.Header;
        brandLogo.Properties.AppearanceReadOnly.Options.UseBackColor = true;

        brandTitleLabel = new LabelControl
        {
            Text = "PROJECT BRAIN",
            Padding = new Padding(0, 9, 14, 0),
            Margin = Padding.Empty,
            AccessibleName = "Project Brain Lite"
        };
        brandTitleLabel.Appearance.ForeColor = UiTheme.Navy;
        brandTitleLabel.Appearance.Font = UiTheme.Mono(10.5f, FontStyle.Bold);
        brandTitleLabel.Appearance.Options.UseForeColor = true;
        brandTitleLabel.Appearance.Options.UseFont = true;

        projectSelector = UiTheme.ComboBox("Current project", dropDownWidth: 240);
        projectSelector.AccessibleDescription = "Choose the project to show in the workspace";
        projectSelector.Width = 218;
        projectSelector.ToolTip = "Switch active project (Ctrl+L)";
        projectSelector.Height = 34;
        projectSelector.Margin = new Padding(0, 1, 8, 0);

        topSidebarToggleButton = UiTheme.Button("", ButtonVariant.Secondary, "Sidebar", compact: true);
        topSidebarToggleButton.AutoSize = false;
        topSidebarToggleButton.Padding = Padding.Empty;
        topSidebarToggleButton.MinimumSize = new Size(34, 34);
        topSidebarToggleButton.Size = new Size(34, 34);
        topSidebarToggleButton.Margin = new Padding(0, 1, 8, 0);
        topSidebarToggleButton.ToolTip = "Toggle navigation (Ctrl+B)";
        topSidebarToggleButton.AccessibleName = "Show or hide projects sidebar";
        topSidebarToggleButton.Click += (_, _) => ToggleExplorerSidebar();

        leftCluster.Controls.Add(topSidebarToggleButton);
        leftCluster.Controls.Add(brandLogo);
        leftCluster.Controls.Add(brandTitleLabel);
        leftCluster.Controls.Add(projectSelector);
        topGrid.Controls.Add(leftCluster, 0, 0);

        // Center: Breadcrumb indicator
        var centerHost = CreateFlatPanel(UiTheme.Header, Padding.Empty);
        centerHost.Dock = DockStyle.Fill;
        breadcrumb.Dock = DockStyle.Fill;
        breadcrumb.MinimumSize = new Size(40, 0);
        breadcrumb.Appearance.Font = UiTheme.Mono(8.2f, FontStyle.Regular);
        breadcrumb.Appearance.ForeColor = UiTheme.TextMuted;
        breadcrumb.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
        breadcrumb.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        breadcrumb.Appearance.TextOptions.Trimming = Trimming.EllipsisCharacter;
        breadcrumb.Appearance.Options.UseFont = true;
        breadcrumb.Appearance.Options.UseForeColor = true;
        breadcrumb.Appearance.Options.UseTextOptions = true;
        centerHost.Controls.Add(breadcrumb);
        topGrid.Controls.Add(centerHost, 1, 0);

        // Right: Refresh + Theme Toggle + "+ New Task"
        var rightCluster = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            BackColor = UiTheme.Header,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };

        quickNewTaskButton = UiTheme.Button("New Task", ButtonVariant.Primary, "Add", compact: true);
        quickNewTaskButton.MinimumSize = new Size(102, 34);
        quickNewTaskButton.Margin = new Padding(0, 1, 0, 0);
        quickNewTaskButton.AccessibleName = "Create or view tasks";
        quickNewTaskButton.Click += async (_, _) => await StartTaskAsync();

        themeToggleButton = UiTheme.Button("", ButtonVariant.Secondary, UiTheme.Mode == ThemeMode.Dark ? "Sun" : "Moon", compact: true);
        themeToggleButton.AutoSize = false;
        themeToggleButton.Size = new Size(34, 34);
        themeToggleButton.MinimumSize = new Size(34, 34);
        themeToggleButton.Margin = new Padding(0, 1, 8, 0);
        themeToggleButton.AccessibleName = "Toggle light and dark theme";
        themeToggleButton.Click += async (_, _) => await RunAsync(ToggleThemeAsync);

        refreshButton = UiTheme.Button("Refresh", ButtonVariant.Secondary, "Refresh", compact: true);
        refreshButton.MinimumSize = new Size(88, 34);
        refreshButton.Margin = new Padding(0, 1, 8, 0);
        refreshButton.AccessibleName = "Refresh projects";
        refreshButton.Click += async (_, _) => await RunAsync(RefreshProjectsAsync);

        rightCluster.Controls.Add(quickNewTaskButton);
        rightCluster.Controls.Add(themeToggleButton);
        rightCluster.Controls.Add(refreshButton);
        topGrid.Controls.Add(rightCluster, 2, 0);
        topBar.Controls.Add(topGrid);

        // =====================================================================
        // 2. WORKSPACE NAV BAR (44px — DevExpress SimpleButton horizontal uppercase tabs)
        // =====================================================================
        navBarHost = CreateFlatPanel(UiTheme.Header, Padding.Empty);
        navBarHost.Dock = DockStyle.Fill;
        navBarHost.Margin = Padding.Empty;
        navBarHost.Controls.Add(navBar);
        navBar.Resize += (_, _) => SizeNavigation();

        // =====================================================================
        // 3. COLLAPSIBLE LEFT PROJECT EXPLORER SIDEBAR (236px — DevExpress AccordionControl)
        // =====================================================================
        explorerSidebar = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = UiTheme.Rail,
            ColumnCount = 1,
            RowCount = 3,
            Margin = Padding.Empty,
            Padding = new Padding(0, 0, 1, 0)
        };
        explorerSidebar.Paint += (_, e) =>
        {
            using var pen = new Pen(UiTheme.Border, 1f);
            e.Graphics.DrawLine(pen, explorerSidebar.Width - 1, 0, explorerSidebar.Width - 1, explorerSidebar.Height);
        };
        explorerSidebar.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        explorerSidebar.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        explorerSidebar.RowStyles.Add(new RowStyle(SizeType.Absolute, 82));

        explorerHeader = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = UiTheme.Rail,
            Padding = new Padding(12, 6, 6, 6),
            Margin = Padding.Empty
        };
        explorerHeader.Paint += (_, e) =>
        {
            using var pen = new Pen(UiTheme.Border, 1f);
            e.Graphics.DrawLine(pen, 8, explorerHeader.Height - 1, explorerHeader.Width - 8, explorerHeader.Height - 1);
        };

        sidebarExplorerTitle = new LabelControl
        {
            Text = "NAVIGATION",
            Dock = DockStyle.Fill,
            AutoSizeMode = LabelAutoSizeMode.None
        };
        sidebarExplorerTitle.Appearance.ForeColor = UiTheme.TextMuted;
        sidebarExplorerTitle.Appearance.Font = UiTheme.Mono(8f, FontStyle.Bold);
        sidebarExplorerTitle.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        sidebarExplorerTitle.Appearance.Options.UseForeColor = true;
        sidebarExplorerTitle.Appearance.Options.UseFont = true;
        sidebarExplorerTitle.Appearance.Options.UseTextOptions = true;

        sidebarProjectsCount = new LabelControl
        {
            Text = "0",
            Dock = DockStyle.Right,
            AutoSizeMode = LabelAutoSizeMode.None,
            Width = 28
        };
        sidebarProjectsCount.Appearance.ForeColor = UiTheme.TextMuted;
        sidebarProjectsCount.Appearance.Font = UiTheme.Mono(8f, FontStyle.Regular);
        sidebarProjectsCount.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
        sidebarProjectsCount.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        sidebarProjectsCount.Appearance.Options.UseForeColor = true;
        sidebarProjectsCount.Appearance.Options.UseFont = true;
        sidebarProjectsCount.Appearance.Options.UseTextOptions = true;

        sidebarToggleButton = UiTheme.Button("", ButtonVariant.Ghost, "ChevronLeft", compact: true);
        sidebarToggleButton.AutoSize = false;
        sidebarToggleButton.Padding = Padding.Empty;
        sidebarToggleButton.Dock = DockStyle.Right;
        sidebarToggleButton.MinimumSize = new Size(30, 28);
        sidebarToggleButton.Width = 34;
        sidebarToggleButton.Margin = Padding.Empty;
        sidebarToggleButton.ToolTip = "Collapse project explorer sidebar";
        sidebarToggleButton.AccessibleName = "Toggle project explorer sidebar";
        sidebarToggleButton.Click += (_, _) => ToggleExplorerSidebar();

        // WinForms dock order: Fill first, then Right controls in reverse visual order
        explorerHeader.Controls.Add(sidebarExplorerTitle);
        explorerHeader.Controls.Add(sidebarProjectsCount);
        explorerHeader.Controls.Add(sidebarToggleButton);
        explorerSidebar.Controls.Add(explorerHeader, 0, 0);

        sidebarProjectsAccordion = new AccordionControl
        {
            Dock = DockStyle.Fill,
            ViewType = AccordionControlViewType.Standard,
            ScrollBarMode = ScrollBarMode.Auto,
            AllowItemSelection = false,
            BorderStyle = BorderStyles.NoBorder,
            ShowFilterControl = ShowFilterControl.Never,
            AccessibleName = "Project explorer"
        };
        sidebarProjectsAccordion.LookAndFeel.UseDefaultLookAndFeel = false;
        sidebarProjectsAccordion.LookAndFeel.Style = LookAndFeelStyle.Flat;
        sidebarProjectsAccordion.ElementClick += (_, args) =>
        {
            if (args.Element?.Tag is Guid projectId)
            {
                var match = projectSelector.Properties.Items.Cast<ProjectChoice>().FirstOrDefault(c => c.Id == projectId);
                if (match is not null) projectSelector.SelectedItem = match;
            }
        };
        explorerSidebar.Controls.Add(navBarHost, 0, 1);

        var observerWrap = CreateFlatPanel(UiTheme.Rail, new Padding(10, 6, 10, 12));
        observerWrap.Dock = DockStyle.Fill;
        observerCard = new DevExpressCardPanel
        {
            Dock = DockStyle.Fill,
            CornerRadius = 10,
            FillColor = UiTheme.Surface,
            BorderColor = UiTheme.Border,
            Padding = new Padding(10, 8, 10, 8)
        };
        dotPanel = new Panel { Location = new Point(10, 11), Size = new Size(12, 12), BackColor = UiTheme.Surface };
        dotPanel.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var glow = new SolidBrush(Color.FromArgb(65, UiTheme.Success));
            e.Graphics.FillEllipse(glow, 0, 0, 11, 11);
            using var dot = new SolidBrush(UiTheme.Success);
            e.Graphics.FillEllipse(dot, 3, 3, 5, 5);
        };
        observerTitleLabel = new LabelControl
        {
            Text = "LOCAL OBSERVER",
            Location = new Point(26, 10),
            AccessibleName = "Local workspace. Private and offline by default."
        };
        observerTitleLabel.Appearance.ForeColor = UiTheme.Navy;
        observerTitleLabel.Appearance.Font = UiTheme.Mono(7.8f, FontStyle.Bold);
        observerTitleLabel.Appearance.Options.UseForeColor = true;
        observerTitleLabel.Appearance.Options.UseFont = true;

        sidebarObserverStatus = new LabelControl
        {
            Text = "active",
            Location = new Point(150, 10)
        };
        sidebarObserverStatus.Appearance.ForeColor = UiTheme.Success;
        sidebarObserverStatus.Appearance.Font = UiTheme.Mono(7.5f, FontStyle.Bold);
        sidebarObserverStatus.Appearance.Options.UseForeColor = true;
        sidebarObserverStatus.Appearance.Options.UseFont = true;

        observerBodyLabel = new LabelControl
        {
            Text = "SQLite · Private & offline",
            Location = new Point(10, 34),
            UseMnemonic = false
        };
        observerBodyLabel.Appearance.ForeColor = UiTheme.TextMuted;
        observerBodyLabel.Appearance.Font = UiTheme.Caption(8f);
        observerBodyLabel.Appearance.Options.UseForeColor = true;
        observerBodyLabel.Appearance.Options.UseFont = true;

        observerCard.Controls.Add(dotPanel);
        observerCard.Controls.Add(observerTitleLabel);
        observerCard.Controls.Add(sidebarObserverStatus);
        observerCard.Controls.Add(observerBodyLabel);
        observerWrap.Controls.Add(observerCard);
        explorerSidebar.Controls.Add(observerWrap, 0, 2);

        // =====================================================================
        // 4. MAIN WORKSPACE CONTENT AREA + DEVEXPRESS XTRATABCONTROL
        // =====================================================================
        tabs = new XtraTabControl
        {
            Dock = DockStyle.Fill,
            ShowTabHeader = DefaultBoolean.False,
            BorderStyle = BorderStyles.NoBorder,
            BorderStylePage = BorderStyles.NoBorder
        };
        tabs.LookAndFeel.UseDefaultLookAndFeel = false;
        tabs.LookAndFeel.Style = LookAndFeelStyle.Flat;
        tabs.Appearance.BackColor = UiTheme.Canvas;
        tabs.Appearance.Options.UseBackColor = true;
        tabs.AppearancePage.PageClient.BackColor = UiTheme.Canvas;
        tabs.AppearancePage.PageClient.Options.UseBackColor = true;

        pageBanner = CreateFlatPanel(UiTheme.Canvas, new Padding(20, 14, 20, 6));
        pageBanner.Dock = DockStyle.Top;
        pageBanner.AutoSize = true;
        pageBanner.AutoSizeMode = AutoSizeMode.GrowAndShrink;

        var bannerStack = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            BackColor = UiTheme.Canvas,
            Margin = Padding.Empty
        };
        pageHeading.UseMnemonic = false;
        pageHeading.Appearance.Font = UiTheme.Heading(15f);
        pageHeading.Appearance.ForeColor = UiTheme.Navy;
        pageHeading.Appearance.TextOptions.HotkeyPrefix = HKeyPrefix.None;
        pageHeading.Appearance.Options.UseFont = true;
        pageHeading.Appearance.Options.UseForeColor = true;
        pageHeading.Appearance.Options.UseTextOptions = true;
        pageHeading.Margin = new Padding(0, 0, 0, 2);

        pageSubtitle.UseMnemonic = false;
        pageSubtitle.Appearance.Font = UiTheme.Caption(8.5f);
        pageSubtitle.Appearance.ForeColor = UiTheme.Muted;
        pageSubtitle.Appearance.TextOptions.HotkeyPrefix = HKeyPrefix.None;
        pageSubtitle.Appearance.Options.UseFont = true;
        pageSubtitle.Appearance.Options.UseForeColor = true;
        pageSubtitle.Appearance.Options.UseTextOptions = true;

        bannerStack.Controls.Add(pageHeading);
        bannerStack.Controls.Add(pageSubtitle);
        pageBanner.Controls.Add(bannerStack);

        projectSelector.SelectedIndexChanged += async (_, _) =>
        {
            if (loadingProjects) return;
            var choice = projectSelector.SelectedItem as ProjectChoice;
            selectedProjectId = choice is null || choice.Id == Guid.Empty ? null : choice.Id;
            RememberProject();
            UpdateChrome();
            RenderSidebarProjects();
            ShowLoading();
            await RunAsync(RefreshCurrentPageAsync);
        };

        // Keep the workspace as the startup tab while ordering the navigation independently.
        AddPage("Workspace");
        navBar.Controls.Clear();
        Group("Overview");
        AddPage("Dashboard");
        AddPage("Projects");
        navBar.Controls.Add(navigationButtons["Workspace"]);
        Group("Planning");
        AddPage("Tasks & milestones");
        PlanningLink("Kanban", "Board");
        PlanningLink("Milestones", "Milestone");
        Group("Knowledge");
        AddPage("Knowledge & decisions");
        AddPage("Evidence & timeline");
        Group("Intelligence");
        AddPage("Project Analyzer");
        AddPage("AI Assistant");
        AddPage("Prompt generator");
        Group("System");
        AddPage("Onboarding");
        AddPage("Backup & settings");
        Group("Projects");
        sidebarProjectsAccordion.Dock = DockStyle.None;
        sidebarProjectsAccordion.Height = 170;
        navBar.Controls.Add(sidebarProjectsAccordion);
        SizeNavigation();
        tabs.SelectedPageChanged += async (_, _) =>
        {
            UpdateChrome();
            ShowLoading();
            await RunAsync(RefreshCurrentPageAsync);
        };

        workspace = CreateFlatPanel(UiTheme.Canvas, Padding.Empty);
        workspace.Dock = DockStyle.Fill;
        workspace.Controls.Add(tabs);
        workspace.Controls.Add(pageBanner);

        bodyGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
            BackColor = UiTheme.Canvas
        };
        bodyGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 236));
        bodyGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        bodyGrid.Controls.Add(explorerSidebar, 0, 0);
        bodyGrid.Controls.Add(workspace, 1, 0);

        Controls.Add(bodyGrid);
        Controls.Add(topBar);

        ApplyStatusBarTheme();
        ApplySidebarAccordionTheme();
        UpdateChrome();
        Shown += async (_, _) => await RunAsync(RefreshProjectsAsync);
    }

    private static PanelControl CreateFlatPanel(Color backColor, Padding padding)
    {
        var panel = new PanelControl
        {
            BorderStyle = BorderStyles.NoBorder,
            Padding = padding
        };
        panel.Appearance.BackColor = backColor;
        panel.Appearance.Options.UseBackColor = true;
        panel.BackColor = backColor;
        return panel;
    }

    private void ApplyStatusBarTheme()
    {
        var p = UiTheme.Current;
        statusBar.Appearance.BackColor = p.Header;
        statusBar.Appearance.ForeColor = p.TextSecondary;
        statusBar.Appearance.Font = UiTheme.Mono(8f);
        statusBar.Appearance.Options.UseBackColor = true;
        statusBar.Appearance.Options.UseForeColor = true;
        statusBar.Appearance.Options.UseFont = true;

        statusItem.ItemAppearance.Normal.ForeColor = p.TextSecondary;
        statusItem.ItemAppearance.Normal.Font = UiTheme.Mono(8f);
        statusItem.ItemAppearance.Normal.Options.UseForeColor = true;
        statusItem.ItemAppearance.Normal.Options.UseFont = true;

        privacyBadgeItem.ItemAppearance.Normal.ForeColor = p.Success;
        privacyBadgeItem.ItemAppearance.Normal.Font = UiTheme.Caption(8.2f, FontStyle.Bold);
        privacyBadgeItem.ItemAppearance.Normal.Options.UseForeColor = true;
        privacyBadgeItem.ItemAppearance.Normal.Options.UseFont = true;
    }

    private void ApplySidebarAccordionTheme()
    {
        var p = UiTheme.Current;
        sidebarProjectsAccordion.BackColor = p.Rail;
        sidebarProjectsAccordion.Appearance.AccordionControl.BackColor = p.Rail;
        sidebarProjectsAccordion.Appearance.AccordionControl.Options.UseBackColor = true;

        sidebarProjectsAccordion.Appearance.Item.Normal.BackColor = p.Rail;
        sidebarProjectsAccordion.Appearance.Item.Normal.ForeColor = p.TextSecondary;
        sidebarProjectsAccordion.Appearance.Item.Normal.Font = UiTheme.Body(9f);
        sidebarProjectsAccordion.Appearance.Item.Normal.Options.UseBackColor = true;
        sidebarProjectsAccordion.Appearance.Item.Normal.Options.UseForeColor = true;
        sidebarProjectsAccordion.Appearance.Item.Normal.Options.UseFont = true;

        sidebarProjectsAccordion.Appearance.Item.Hovered.BackColor = p.SurfaceHover;
        sidebarProjectsAccordion.Appearance.Item.Hovered.ForeColor = p.TextPrimary;
        sidebarProjectsAccordion.Appearance.Item.Hovered.Options.UseBackColor = true;
        sidebarProjectsAccordion.Appearance.Item.Hovered.Options.UseForeColor = true;

        sidebarProjectsAccordion.Appearance.Item.Pressed.BackColor = p.AccentSoft;
        sidebarProjectsAccordion.Appearance.Item.Pressed.ForeColor = p.Accent;
        sidebarProjectsAccordion.Appearance.Item.Pressed.Font = UiTheme.Body(9f, FontStyle.Bold);
        sidebarProjectsAccordion.Appearance.Item.Pressed.Options.UseBackColor = true;
        sidebarProjectsAccordion.Appearance.Item.Pressed.Options.UseForeColor = true;
        sidebarProjectsAccordion.Appearance.Item.Pressed.Options.UseFont = true;
    }

    private void ToggleExplorerSidebar()
    {
        sidebarCollapsed = !sidebarCollapsed;
        bodyGrid.SuspendLayout();
        explorerHeader.SuspendLayout();
        try
        {
            bodyGrid.ColumnStyles[0] = new ColumnStyle(SizeType.Absolute, LogicalToDeviceUnits(sidebarCollapsed ? 68 : 236));
            explorerHeader.Padding = sidebarCollapsed ? new Padding(5, 6, 5, 6) : new Padding(12, 6, 6, 6);
            sidebarExplorerTitle.Visible = !sidebarCollapsed;
            sidebarProjectsCount.Visible = !sidebarCollapsed;
            sidebarProjectsAccordion.Visible = !sidebarCollapsed;
            foreach (var header in navBar.Controls.OfType<LabelControl>()) header.Visible = !sidebarCollapsed;
            explorerSidebar.RowStyles[2].Height = sidebarCollapsed ? 0 : LogicalToDeviceUnits(82);
            SizeNavigation();
            observerCard.Visible = !sidebarCollapsed;

            sidebarToggleButton.Dock = sidebarCollapsed ? DockStyle.Fill : DockStyle.Right;
            if (!sidebarCollapsed) sidebarToggleButton.Width = 34;
            sidebarToggleButton.IconName = sidebarCollapsed ? "ChevronRight" : "ChevronLeft";
            sidebarToggleButton.Variant = sidebarCollapsed ? ButtonVariant.Secondary : ButtonVariant.Ghost;
            sidebarToggleButton.ToolTip = sidebarCollapsed ? "Expand project explorer sidebar" : "Collapse project explorer sidebar";
            sidebarToggleButton.RefreshTheme();
            sidebarToggleButton.BringToFront();
        }
        finally
        {
            explorerHeader.ResumeLayout(true);
            bodyGrid.ResumeLayout(true);
            bodyGrid.PerformLayout();
        }
    }

    private void RenderSidebarProjects()
    {
        var p = UiTheme.Current;
        sidebarProjectsAccordion.BeginUpdate();
        try
        {
            sidebarProjectsAccordion.Elements.Clear();

            sidebarProjectsCount.Text = cachedProjects.Count.ToString(CultureInfo.InvariantCulture);
            sidebarObserverStatus.Text = selectedProjectId.HasValue ? "active" : "idle";
            sidebarObserverStatus.Appearance.ForeColor = selectedProjectId.HasValue ? p.Success : p.TextMuted;

            if (cachedProjects.Count == 0)
            {
                var emptyItem = new AccordionControlElement
                {
                    Style = ElementStyle.Item,
                    Text = "No projects yet",
                    Enabled = false
                };
                sidebarProjectsAccordion.Elements.Add(emptyItem);
                return;
            }

            AccordionControlElement? activeElement = null;
            foreach (var project in cachedProjects.Take(20))
            {
                var isActive = selectedProjectId == project.Id;
                var element = new AccordionControlElement
                {
                    Style = ElementStyle.Item,
                    Text = project.Name,
                    Tag = project.Id
                };
                element.ImageOptions.Image = UiTheme.IconImage("Projects", isActive ? p.Accent : p.TextMuted, 15);
                if (isActive)
                {
                    element.Appearance.Normal.BackColor = p.SurfaceElevated;
                    element.Appearance.Normal.ForeColor = p.Accent;
                    element.Appearance.Normal.Font = UiTheme.Body(9f, FontStyle.Bold);
                    element.Appearance.Normal.Options.UseBackColor = true;
                    element.Appearance.Normal.Options.UseForeColor = true;
                    element.Appearance.Normal.Options.UseFont = true;
                    activeElement = element;
                }
                sidebarProjectsAccordion.Elements.Add(element);
            }

            sidebarProjectsAccordion.SelectedElement = activeElement;
        }
        finally
        {
            sidebarProjectsAccordion.EndUpdate();
        }
    }

    private ThemeMode ReadTheme()
    {
        try
        {
            var file = Path.Combine(PreferencesDirectory, "theme");
            if (File.Exists(file) && File.ReadAllText(file).Trim() == nameof(ThemeMode.Light))
                return ThemeMode.Light;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // A missing or unreadable preference must not block startup.
        }
        return ThemeMode.Dark;
    }

    private async Task ToggleThemeAsync()
    {
        var mode = UiTheme.ToggleTheme();
        ApplyShellTheme();
        try
        {
            Directory.CreateDirectory(PreferencesDirectory);
            File.WriteAllText(Path.Combine(PreferencesDirectory, "theme"), mode.ToString());
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            XtraMessageBox.Show(this, "Theme changed for this session. Check write access to the preferences folder.",
                "Could not save theme", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        await RefreshCurrentPageAsync();
    }

    private void ApplyShellTheme()
    {
        var p = UiTheme.Current;
        UiTheme.ApplyWindowChrome(this);
        BackColor = p.Canvas;
        workspace.Appearance.BackColor = p.Canvas;
        workspace.BackColor = p.Canvas;
        tabs.Appearance.BackColor = p.Canvas;
        tabs.AppearancePage.PageClient.BackColor = p.Canvas;
        bodyGrid.BackColor = p.Canvas;
        pageBanner.Appearance.BackColor = p.Canvas;
        pageBanner.BackColor = p.Canvas;
        foreach (Control c in pageBanner.Controls) c.BackColor = p.Canvas;
        pageHeading.Appearance.ForeColor = p.TextPrimary;
        pageSubtitle.Appearance.ForeColor = p.TextSecondary;

        topBar.Appearance.BackColor = p.Header;
        topBar.BackColor = p.Header;
        foreach (Control c in topBar.Controls)
        {
            c.BackColor = p.Header;
            foreach (Control nested in c.Controls)
            {
                if (nested is PanelControl panel)
                {
                    panel.Appearance.BackColor = p.Header;
                    panel.BackColor = p.Header;
                }
                else if (nested is FlowLayoutPanel or Panel)
                {
                    nested.BackColor = p.Header;
                }
                foreach (Control leaf in nested.Controls)
                {
                    if (leaf is PictureEdit pic)
                    {
                        pic.Properties.Appearance.BackColor = p.Header;
                        pic.Properties.AppearanceReadOnly.BackColor = p.Header;
                    }
                }
            }
        }
        brandTitleLabel.Appearance.ForeColor = p.TextPrimary;
        breadcrumb.Appearance.ForeColor = p.TextMuted;
        navBarHost.Appearance.BackColor = p.Header;
        navBarHost.BackColor = p.Header;
        navBar.BackColor = p.Header;
        foreach (var header in navBar.Controls.OfType<LabelControl>())
            header.Appearance.ForeColor = p.TextSecondary;

        explorerSidebar.BackColor = p.Rail;
        foreach (Control c in explorerSidebar.Controls)
        {
            if (c is PanelControl panel)
            {
                panel.Appearance.BackColor = p.Rail;
                panel.BackColor = p.Rail;
            }
            else if (c is Panel or TableLayoutPanel or FlowLayoutPanel)
            {
                c.BackColor = p.Rail;
            }
        }
        sidebarExplorerTitle.Appearance.ForeColor = p.TextMuted;
        sidebarProjectsCount.Appearance.ForeColor = p.TextMuted;
        ApplySidebarAccordionTheme();

        observerCard.FillColor = p.Surface;
        observerCard.BorderColor = p.Border;
        dotPanel.BackColor = p.Surface;
        observerTitleLabel.Appearance.ForeColor = p.TextPrimary;
        observerBodyLabel.Appearance.ForeColor = p.TextMuted;
        sidebarObserverStatus.Appearance.ForeColor = selectedProjectId.HasValue ? p.Success : p.TextMuted;

        ApplyStatusBarTheme();
        DevExpressUiControlFactory.ApplyComboTheme(projectSelector, p);
        refreshButton.RefreshTheme();
        quickNewTaskButton.RefreshTheme();
        topSidebarToggleButton.RefreshTheme();
        sidebarToggleButton.RefreshTheme();
        themeToggleButton.IconName = p.Mode == ThemeMode.Dark ? "Sun" : "Moon";
        themeToggleButton.RefreshTheme();

        foreach (var page in pages.Values)
        {
            page.Appearance.PageClient.BackColor = p.Canvas;
            page.BackColor = p.Canvas;
        }
        foreach (var btn in navigationButtons.Values)
            btn.RefreshTheme();

        RenderSidebarProjects();
        topBar.Invalidate(true);
        SizeNavigation();
        navBarHost.Invalidate(true);
        explorerSidebar.Invalidate(true);
        UpdateChrome();
    }

    private bool milestoneFocus;

    private void Group(string title)
    {
        var caption = new LabelControl
        {
            Text = title.ToUpperInvariant(),
            AutoSizeMode = LabelAutoSizeMode.None,
            Height = LogicalToDeviceUnits(22),
            Margin = new Padding(10, 3, 0, 0)
        };
        caption.Appearance.Font = UiTheme.Caption(8f, FontStyle.Bold);
        caption.Appearance.ForeColor = UiTheme.Muted;
        navBar.Controls.Add(caption);
    }

    private void SizeNavigation()
    {
        var width = Math.Max(30, navBar.Width - navBar.Padding.Horizontal - SystemInformation.VerticalScrollBarWidth - 4);
        foreach (Control child in navBar.Controls)
        {
            child.Width = Math.Max(24, width - child.Margin.Horizontal);
            if (child is DevExpressNavButton button)
                button.Height = LogicalToDeviceUnits(sidebarCollapsed ? 32 : 31);
        }
    }

    private void PlanningLink(string title, string icon)
    {
        var button = UiTheme.Controls.CreateNavigationButton(title, icon, $"Show {title}");
        button.ToolTip = title;
        button.Click += async (_, _) => await OpenPlanningAsync(title);
        navigationButtons.Add(title, button);
        navBar.Controls.Add(button);
    }

    private async Task OpenPlanningAsync(string view)
    {
        planningList = view == "Tasks";
        milestoneFocus = view == "Milestones";
        if (tabs.SelectedTabPage != Page("Tasks & milestones")) SelectPage("Tasks & milestones");
        else await RunAsync(ShowPlanningAsync);
        UpdateChrome();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.B)) ToggleExplorerSidebar();
        else if (keyData == (Keys.Control | Keys.L)) { projectSelector.Focus(); projectSelector.ShowPopup(); }
        else if (keyData == Keys.F5) refreshButton.PerformClick();
        else return base.ProcessCmdKey(ref msg, keyData);
        return true;
    }

    private void AddPage(string name)
    {
        var page = new XtraTabPage
        {
            Text = name,
            Padding = new Padding(20, 8, 20, 16),
            BackColor = UiTheme.Canvas
        };
        page.Appearance.PageClient.BackColor = UiTheme.Canvas;
        page.Appearance.PageClient.Options.UseBackColor = true;
        pages.Add(name, page);
        tabs.TabPages.Add(page);

        var label = name switch
        {
            "Dashboard" => "Dashboard",
            "Workspace" => "Workspace",
            "Tasks & milestones" => "Tasks",
            "Onboarding" => "Reports",
            "Project Analyzer" => "Analyzer",
            "Knowledge & decisions" => "Memory Center",
            "Evidence & timeline" => "Timeline",
            "Prompt generator" => "Prompt Generator",
            "Backup & settings" => "Settings",
            _ => name
        };

        var button = UiTheme.Controls.CreateNavigationButton(label, NavigationIcon(name), $"Open {label}");
        button.ToolTip = name == "Onboarding" ? "Reports, onboarding and export" : label;
        if (name == "Tasks & milestones") button.Click += async (_, _) => await OpenPlanningAsync("Tasks");
        else button.Click += (_, _) => tabs.SelectedTabPage = page;
        navigationButtons.Add(name, button);
        navBar.Controls.Add(button);
    }

    private static string NavigationIcon(string pageName) => pageName switch
    {
        "Workspace" => "Workspace",
        "Dashboard" => "Overview",
        "Project Analyzer" => "Overview",
        "Projects" => "Projects",
        "Tasks & milestones" => "Tasks",
        "Knowledge & decisions" => "Knowledge",
        "Evidence & timeline" => "Evidence",
        "AI Assistant" => "Ollama",
        "Prompt generator" => "Prompt",
        "Onboarding" => "Onboarding",
        "Backup & settings" => "Settings",
        _ => throw new ArgumentOutOfRangeException(nameof(pageName), pageName, "Unknown navigation page.")
    };

    private void UpdateChrome()
    {
        var name = tabs.SelectedTabPage?.Text ?? "Dashboard";
        var active = name == "Tasks & milestones" ? milestoneFocus ? "Milestones" : planningList ? name : "Kanban" : name;
        var project = (projectSelector.SelectedItem as ProjectChoice)?.Name ?? "Workspace";
        breadcrumb.Text = $"{project.ToUpperInvariant()}   /   {navigationButtons[active].Text.ToUpperInvariant()}";
        pageHeading.Text = name switch
        {
            "Dashboard" => "Project Overview",
            "Workspace" => "Context Center",
            "Tasks & milestones" => milestoneFocus ? "Milestones" : planningList ? "Task list" : "Kanban",
            "Onboarding" => "Reports & onboarding",
            "Knowledge & decisions" => "Memory Center",
            "Evidence & timeline" => "Evidence & Timeline",
            "Prompt generator" => "AI Prompt Workspace",
            "Backup & settings" => "Backup & Settings",
            _ => name
        };
        pageSubtitle.Text = name switch
        {
            "Workspace" => "Manage your project, review tasks and resume work.",
            "Project Analyzer" => "Offline health, risks and next actions from saved project records.",
            "Dashboard" => selectedProjectId is null ? "Start a new project or import an existing workspace." : "Progress, upcoming deadlines and next actions.",
            "Projects" => "Create, search and manage your local SQLite project workspaces.",
            "Tasks & milestones" => "Plan milestones, move tasks across columns and explicitly verify completed work.",
            "Knowledge & decisions" => "Keep architectural notes, saved conversations and technical decisions together.",
            "Evidence & timeline" => "Inspect linked references and the chronological project activity stream.",
            "AI Assistant" => "Ask about saved project records. Review suggestions before saving.",
            "Prompt generator" => "Build a redacted local prompt draft and refine with Ollama or consented OpenAI.",
            "Onboarding" => "Generate a project brief, export context or safely import a workspace.",
            "Backup & settings" => "Protect local SQLite data and manage encrypted optional API credentials.",
            _ => string.Empty
        };

        foreach (var pair in navigationButtons)
            pair.Value.Active = pair.Key == active;
        if (navBar.Visible) navBar.ScrollControlIntoView(navigationButtons[active]);
    }

    private Guid RequireProject() => selectedProjectId ?? throw new InvalidOperationException("Select or create a project first.");

    private async Task RunAsync(Func<Task> action)
    {
        if (IsDisposed) return;
        UseWaitCursor = true;
        statusItem.Caption = "Working...";
        activityIndicatorItem.Visibility = BarItemVisibility.Always;
        try
        {
            await action();
            statusItem.Caption = "Ready";
        }
        catch (Exception error)
        {
            statusItem.Caption = $"Failed: {error.Message}";
            XtraMessageBox.Show(this, error.Message, "Project Brain Lite", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            UseWaitCursor = false;
            activityIndicatorItem.Visibility = BarItemVisibility.Never;
        }
    }

    private async Task RefreshProjectsAsync()
    {
        var refreshVersion = ++projectRefreshVersion;
        var previous = selectedProjectId ?? ReadLastProject();
        var projects = await ReadPagesAsync(offset => services.Projects.SearchAsync(
            null, includeArchived: true, limit: 100, offset: offset));
        if (refreshVersion != projectRefreshVersion || IsDisposed) return;
        cachedProjects = projects;
        loadingProjects = true;
        try
        {
            projectSelector.Properties.Items.BeginUpdate();
            try
            {
                projectSelector.Properties.Items.Clear();
                foreach (var project in projects)
                    projectSelector.Properties.Items.Add(new ProjectChoice(project.Id, project.Name, project.Lifecycle.ToString()));
                if (projects.Count == 0)
                {
                    projectSelector.Properties.Items.Add(new ProjectChoice(Guid.Empty, "No project selected", "Placeholder"));
                    projectSelector.SelectedIndex = 0;
                }
                else
                {
                    var index = projects.ToList().FindIndex(item => item.Id == previous);
                    projectSelector.SelectedIndex = index >= 0 ? index : 0;
                }
            }
            finally
            {
                projectSelector.Properties.Items.EndUpdate();
            }
            var choice = projectSelector.SelectedItem as ProjectChoice;
            selectedProjectId = choice is null || choice.Id == Guid.Empty ? null : choice.Id;
            UpdateChrome();
            RenderSidebarProjects();
        }
        finally { loadingProjects = false; }
        RememberProject();
        if (previous != selectedProjectId) ShowLoading();
        await RefreshCurrentPageAsync();
    }

    private static async Task<IReadOnlyList<T>> ReadPagesAsync<T>(Func<int, Task<IReadOnlyList<T>>> readPage)
    {
        const int pageSize = 100;
        const int maximumRows = 5_000;
        var rows = new List<T>();
        while (true)
        {
            var page = await readPage(rows.Count);
            rows.AddRange(page);
            if (rows.Count > maximumRows)
                throw new InvalidOperationException("This view exceeds 5,000 records. Narrow the search or archive older items.");
            if (page.Count < pageSize) return rows;
        }
    }

    private async Task RefreshCurrentPageAsync()
    {
        if (tabs.SelectedTabPage is null) return;
        switch (tabs.SelectedTabPage.Text)
        {
            case "Workspace": await ShowWorkspaceAsync(); break;
            case "Project Analyzer": await ShowAnalyzerAsync(); break;
            case "Dashboard": await ShowDashboardAsync(); break;
            case "Projects": await ShowProjectsAsync(); break;
            case "Tasks & milestones": await ShowPlanningAsync(); break;
            case "Knowledge & decisions": await ShowKnowledgeAsync(); break;
            case "Evidence & timeline": await ShowEvidenceAsync(); break;
            case "AI Assistant": await ShowAssistantAsync(); break;
            case "Prompt generator": await ShowPromptsAsync(); break;
            case "Onboarding": await ShowOnboardingAsync(); break;
            case "Backup & settings": await ShowSettingsAsync(); break;
        }
    }

    private XtraTabPage Page(string name) => pages[name];
    private void SelectPage(string name) => tabs.SelectedTabPage = Page(name);

    private void ShowLoading()
    {
        if (tabs.SelectedTabPage is not { } page) return;
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = UiTheme.Canvas,
            AccessibleName = "Loading project information"
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        var loadingLabel = new LabelControl
        {
            Text = "Loading project workspace...",
            Anchor = AnchorStyles.Bottom
        };
        loadingLabel.Appearance.ForeColor = UiTheme.Muted;
        loadingLabel.Appearance.Font = UiTheme.Body(10.5f);
        loadingLabel.Appearance.Options.UseForeColor = true;
        loadingLabel.Appearance.Options.UseFont = true;
        layout.Controls.Add(loadingLabel, 0, 0);

        var marquee = UiTheme.Controls.CreateMarqueeProgressBar();
        marquee.Anchor = AnchorStyles.Top;
        marquee.Margin = new Padding(0, 14, 0, 0);
        layout.Controls.Add(marquee, 0, 1);
        Render(page, layout);
    }

    private static FlowLayoutPanel Toolbar() => new()
    {
        Dock = DockStyle.Top,
        AutoSize = true,
        AutoSizeMode = AutoSizeMode.GrowAndShrink,
        MinimumSize = new Size(0, 42),
        WrapContents = true,
        FlowDirection = FlowDirection.LeftToRight,
        Padding = new Padding(0, 2, 0, 3),
        BackColor = UiTheme.Canvas,
        AccessibleName = "Page actions and filters"
    };

    private static DevExpressButton Action(string text, Func<Task> handler, ButtonVariant? variant = null, string? icon = null)
    {
        var resolved = variant ?? UiTheme.InferVariant(text);
        var button = UiTheme.Button(text, resolved, icon);
        button.AccessibleName = text;
        button.ToolTip = text;
        button.Click += async (_, _) => await handler();
        return button;
    }

    private static GridControl Grid() => UiTheme.Grid();

    private void Render(XtraTabPage page, Control content, Control? toolbar = null)
    {
        if (tabs.SelectedTabPage != page)
        {
            content.Dispose();
            toolbar?.Dispose();
            return;
        }
        renderingPage = true;
        page.SuspendLayout();
        try
        {
            var previous = page.Controls.Cast<Control>().ToArray();
            foreach (var control in previous) control.Visible = false;
            page.Controls.Add(content);
            if (toolbar is not null)
            {
                page.Controls.Add(toolbar);
                toolbar.SendToBack();
            }
            content.BringToFront();
            if (previous.Length > 0)
                BeginInvoke(new Action(() =>
                {
                    renderingPage = true;
                    try
                    {
                        foreach (var control in previous)
                        {
                            page.Controls.Remove(control);
                            control.Dispose();
                        }
                    }
                    finally { renderingPage = false; }
                }));
        }
        finally
        {
            page.ResumeLayout();
            renderingPage = false;
        }
    }

    private Control Empty(string text)
    {
        if (selectedProjectId is not null)
        {
            var emptyLabel = new LabelControl
            {
                Text = text,
                Dock = DockStyle.Fill,
                AutoSizeMode = LabelAutoSizeMode.None,
                AccessibleName = text
            };
            emptyLabel.Appearance.ForeColor = UiTheme.Muted;
            emptyLabel.Appearance.Font = UiTheme.Body(10.5f);
            emptyLabel.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
            emptyLabel.Appearance.TextOptions.VAlignment = VertAlignment.Center;
            emptyLabel.Appearance.Options.UseForeColor = true;
            emptyLabel.Appearance.Options.UseFont = true;
            emptyLabel.Appearance.Options.UseTextOptions = true;
            return emptyLabel;
        }

        var p = UiTheme.Current;
        var frame = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1, BackColor = p.Canvas, Padding = new Padding(24) };
        frame.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        frame.RowStyles.Add(new RowStyle(SizeType.Absolute, 360));
        frame.RowStyles.Add(new RowStyle(SizeType.Percent, 50));

        var card = UiTheme.Card(new Padding(32), accentStripe: p.Accent);
        card.Size = new Size(680, 360);
        card.Anchor = AnchorStyles.None;
        frame.SizeChanged += (_, _) => card.Width = Math.Max(320, Math.Min(700, frame.ClientSize.Width - frame.Padding.Horizontal - 8));

        var content = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 5, ColumnCount = 1, BackColor = p.Surface };
        content.RowStyles.Add(new RowStyle(SizeType.Absolute, 68));
        content.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        content.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        content.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        content.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var emblem = new PictureEdit
        {
            Image = UiTheme.BrandEmblem(52),
            Size = new Size(56, 56),
            Anchor = AnchorStyles.None,
            AccessibleName = "Project workspace icon"
        };
        emblem.Properties.BorderStyle = BorderStyles.NoBorder;
        emblem.Properties.SizeMode = PictureSizeMode.Clip;
        emblem.Properties.ShowMenu = false;
        emblem.Properties.ReadOnly = true;
        emblem.Properties.Appearance.BackColor = p.Surface;
        emblem.Properties.Appearance.Options.UseBackColor = true;
        emblem.Properties.AppearanceReadOnly.BackColor = p.Surface;
        emblem.Properties.AppearanceReadOnly.Options.UseBackColor = true;
        content.Controls.Add(emblem, 0, 0);

        var titleLbl = new LabelControl
        {
            Text = "Create your first project",
            Dock = DockStyle.Fill,
            AutoSizeMode = LabelAutoSizeMode.None,
            AccessibleName = "Create your first project"
        };
        titleLbl.Appearance.ForeColor = p.TextPrimary;
        titleLbl.Appearance.Font = UiTheme.Heading(19);
        titleLbl.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
        titleLbl.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        titleLbl.Appearance.Options.UseForeColor = true;
        titleLbl.Appearance.Options.UseFont = true;
        titleLbl.Appearance.Options.UseTextOptions = true;
        content.Controls.Add(titleLbl, 0, 1);

        var subLbl = new LabelControl
        {
            Text = "Save projects and tasks locally. Link a folder or use AI when needed.",
            Dock = DockStyle.Fill,
            AutoSizeMode = LabelAutoSizeMode.None
        };
        subLbl.Appearance.ForeColor = p.TextSecondary;
        subLbl.Appearance.Font = UiTheme.Body(9.5f);
        subLbl.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
        subLbl.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        subLbl.Appearance.TextOptions.WordWrap = WordWrap.Wrap;
        subLbl.Appearance.Options.UseForeColor = true;
        subLbl.Appearance.Options.UseFont = true;
        subLbl.Appearance.Options.UseTextOptions = true;
        content.Controls.Add(subLbl, 0, 2);

        var pills = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = p.Surface
        };
        var pill1 = UiTheme.Badge("Local SQLite", p.AccentSoft, p.Accent, showDot: true);
        var pill2 = UiTheme.Badge("DevExpress UI", p.SuccessSoft, p.Success, showDot: true);
        var pill3 = UiTheme.Badge("Offline AI Prompts", p.WarningSoft, p.Warning, showDot: true);
        pills.Controls.Add(pill1);
        pills.Controls.Add(pill2);
        pills.Controls.Add(pill3);
        pills.SizeChanged += (_, _) =>
        {
            var total = pill1.Width + pill2.Width + pill3.Width + 24;
            pills.Padding = new Padding(Math.Max(0, (pills.ClientSize.Width - total) / 2), 8, 0, 0);
        };
        content.Controls.Add(pills, 0, 3);

        var actions = new FlowLayoutPanel
        {
            AutoScroll = true,
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            BackColor = p.Surface
        };
        var create = UiTheme.Button("Create project", ButtonVariant.Primary, "Add");
        create.AutoSize = false;
        create.Size = new Size(164, 42);
        create.Click += async (_, _) => await RunAsync(CreateProjectAsync);
        var folder = UiTheme.Button("Open project folder", ButtonVariant.Secondary, "Open");
        folder.AutoSize = false;
        folder.Size = new Size(190, 42);
        folder.Click += async (_, _) => await RunAsync(OpenWorkspaceFolderAsync);

        var import = UiTheme.Button("Import a project", ButtonVariant.Secondary, "Import");
        import.AutoSize = false;
        import.Size = new Size(164, 42);
        import.Click += (_, _) => tabs.SelectedTabPage = Page("Onboarding");

        actions.Controls.Add(create);
        actions.Controls.Add(folder);
        actions.Controls.Add(import);
        actions.SizeChanged += (_, _) =>
        {
            var groupWidth = create.Width + folder.Width + folder.Margin.Horizontal + import.Width + create.Margin.Horizontal + import.Margin.Horizontal;
            actions.Padding = new Padding(Math.Max(0, (actions.ClientSize.Width - groupWidth) / 2), 12, 0, 0);
        };
        content.Controls.Add(actions, 0, 4);

        card.Controls.Add(content);
        frame.Controls.Add(card, 0, 1);
        return frame;
    }

    private bool Confirm(string text) => XtraMessageBox.Show(this, text, "Confirm action",
        MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes;

    private sealed record ProjectChoice(Guid Id, string Name, string Lifecycle)
    {
        public override string ToString() => Lifecycle == "Archived" ? $"{Name} (archived)" : Name;
    }

    private bool IsCurrent(XtraTabPage page, Guid projectId) =>
        !IsDisposed && selectedProjectId == projectId && tabs.SelectedTabPage == page;

    private static SplitContainerControl VerticalSections()
    {
        var container = UiTheme.SplitContainer(horizontalLayout: false, splitterPosition: 190);
        container.SizeChanged += (_, _) =>
        {
            var available = container.ClientSize.Height - Math.Max(6, container.SplitterBounds.Height);
            if (available >= 260)
                container.SplitterPosition = Math.Clamp((int)(available * 0.34), 130, available - 130);
        };
        return container;
    }
}
