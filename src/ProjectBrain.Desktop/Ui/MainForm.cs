using System.Drawing;
using System.Drawing.Drawing2D;
using ProjectBrain.Application.Projects;
using ProjectBrain.Desktop.Ui.Controls;
using ProjectBrain.Desktop.Ui.Theming;

namespace ProjectBrain.Desktop.Ui;

public sealed partial class MainForm : Form
{
    private static readonly string[] AllStatuses = ["All statuses"];
    private static readonly string[] NoMilestone = ["(None)"];
    private static readonly string[] ProjectEvidence = ["(Project)"];
    private readonly DesktopServices services;
    private readonly ModernComboBox projectSelector = new() { AccessibleName = "Current project" };
    private readonly ModernComboFrame projectSelectorFrame;
    private readonly BorderlessTabControl tabs = new() { Dock = DockStyle.Fill };
    private readonly ToolStripStatusLabel status = new("Ready");
    private readonly ToolStripProgressBar activityIndicator = new() { Style = ProgressBarStyle.Marquee, MarqueeAnimationSpeed = 25, Visible = false };
    private readonly StatusStrip statusStrip = new() { AccessibleName = "Application status", SizingGrip = false };
    private readonly Dictionary<string, TabPage> pages = new();
    private readonly Dictionary<string, ModernNavButton> navigationButtons = new();
    private readonly FlowLayoutPanel navBar = new() { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, AutoScroll = false, Padding = new Padding(14, 2, 14, 0) };
    private readonly Label breadcrumb = new() { AutoSize = true, UseMnemonic = false, Margin = Padding.Empty };
    private readonly Label pageHeading = new() { AutoSize = true, UseMnemonic = false, Margin = Padding.Empty };
    private readonly Label pageSubtitle = new() { AutoSize = true, UseMnemonic = false, Margin = Padding.Empty };
    private readonly Panel topBar;
    private readonly Panel navBarHost;
    private readonly Panel pageBanner;
    private readonly TableLayoutPanel explorerSidebar;
    private readonly FlowLayoutPanel sidebarProjectsList;
    private readonly Label sidebarProjectsCount;
    private readonly Label sidebarObserverStatus;
    private readonly TableLayoutPanel bodyGrid;
    private readonly Panel workspace;
    private readonly ModernButton refreshButton;
    private readonly ModernButton themeToggleButton;
    private readonly ModernButton quickNewTaskButton;
    private readonly ModernButton sidebarToggleButton;
    private readonly Label brandTitleLabel;
    private readonly Label sidebarExplorerTitle;
    private readonly RoundedPanel observerCard;
    private readonly Label observerTitleLabel;
    private readonly Label observerBodyLabel;
    private bool sidebarCollapsed;
    private IReadOnlyList<ProjectRecord> cachedProjects = [];
    private Guid? selectedProjectId;
    private bool loadingProjects;
    private int projectRefreshVersion;
    private bool renderingPage;

    public Guid? SelectedProjectId => selectedProjectId;

    public MainForm(DesktopServices services)
    {
        this.services = services ?? throw new ArgumentNullException(nameof(services));
        Text = "Project Brain Lite";
        MinimumSize = new Size(980, 660);
        Size = new Size(1440, 900);
        StartPosition = FormStartPosition.CenterScreen;
        Font = UiTheme.Body();
        AutoScaleMode = AutoScaleMode.Dpi;
        DoubleBuffered = true;
        BackColor = UiTheme.Canvas;
        Icon = UiTheme.AppIcon();

        HandleCreated += (_, _) => UiTheme.ApplyWindowChrome(this);

        // =====================================================================
        // 1. TOP BAR (54px — AxiomNode TopBar: Coral emblem + PROJECT BRAIN + project pill + actions)
        // =====================================================================
        topBar = new Panel
        {
            Dock = DockStyle.Top,
            Height = 54,
            BackColor = UiTheme.Header,
            Padding = new Padding(14, 8, 14, 8)
        };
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

        var brandLogo = new PictureBox
        {
            Image = UiTheme.BrandEmblem(28),
            Size = new Size(30, 36),
            SizeMode = PictureBoxSizeMode.CenterImage,
            BackColor = UiTheme.Header,
            Margin = new Padding(0, 0, 8, 0),
            AccessibleName = "Project Brain logo"
        };
        brandTitleLabel = new Label
        {
            Text = "PROJECT BRAIN",
            AutoSize = true,
            ForeColor = UiTheme.Navy,
            BackColor = UiTheme.Header,
            Font = UiTheme.Mono(10.5f, FontStyle.Bold),
            Padding = new Padding(0, 9, 14, 0),
            Margin = Padding.Empty,
            AccessibleName = "Project Brain Lite"
        };

        projectSelector.AccessibleDescription = "Choose the project to show in the workspace";
        projectSelectorFrame = new ModernComboFrame(projectSelector)
        {
            Width = 196,
            Height = 34,
            Margin = new Padding(0, 1, 8, 0)
        };

        leftCluster.Controls.Add(brandLogo);
        leftCluster.Controls.Add(brandTitleLabel);
        leftCluster.Controls.Add(projectSelectorFrame);
        topGrid.Controls.Add(leftCluster, 0, 0);

        // Center: Breadcrumb pill indicator
        var centerHost = new Panel { Dock = DockStyle.Fill, BackColor = UiTheme.Header };
        breadcrumb.Font = UiTheme.Mono(8.2f, FontStyle.Regular);
        breadcrumb.ForeColor = UiTheme.TextMuted;
        breadcrumb.BackColor = UiTheme.Header;
        breadcrumb.Dock = DockStyle.Fill;
        breadcrumb.TextAlign = ContentAlignment.MiddleCenter;
        centerHost.Controls.Add(breadcrumb);
        topGrid.Controls.Add(centerHost, 1, 0);

        // Right: Refresh + Theme Toggle + Warm Alabaster Pill "+ New Task"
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

        quickNewTaskButton = new ModernButton
        {
            Text = "New Task",
            IconName = "Add",
            Variant = ButtonVariant.Primary,
            Compact = true,
            CornerRadius = 16,
            AutoSize = true,
            MinimumSize = new Size(102, 34),
            Margin = new Padding(0, 1, 0, 0),
            AccessibleName = "Create or view tasks"
        };
        quickNewTaskButton.Click += (_, _) => tabs.SelectedTab = Page("Tasks & milestones");

        themeToggleButton = new ModernButton
        {
            Text = "",
            IconName = UiTheme.Mode == ThemeMode.Dark ? "Sun" : "Moon",
            Variant = ButtonVariant.Secondary,
            Compact = true,
            CornerRadius = 8,
            AutoSize = false,
            Size = new Size(34, 34),
            MinimumSize = new Size(34, 34),
            Margin = new Padding(0, 1, 8, 0),
            AccessibleName = "Toggle light and dark theme"
        };
        themeToggleButton.Click += async (_, _) => await RunAsync(ToggleThemeAsync);

        refreshButton = new ModernButton
        {
            Text = "Refresh",
            IconName = "Refresh",
            Variant = ButtonVariant.Secondary,
            Compact = true,
            CornerRadius = 8,
            AutoSize = true,
            MinimumSize = new Size(88, 34),
            Margin = new Padding(0, 1, 8, 0),
            AccessibleName = "Refresh projects"
        };
        refreshButton.Click += async (_, _) => await RunAsync(RefreshProjectsAsync);

        rightCluster.Controls.Add(quickNewTaskButton);
        rightCluster.Controls.Add(themeToggleButton);
        rightCluster.Controls.Add(refreshButton);
        topGrid.Controls.Add(rightCluster, 2, 0);
        topBar.Controls.Add(topGrid);

        // =====================================================================
        // 2. WORKSPACE NAV BAR (44px — AxiomNode horizontal uppercase monospace tabs + coral underline)
        // =====================================================================
        navBarHost = new Panel
        {
            Dock = DockStyle.Top,
            Height = 44,
            BackColor = UiTheme.Header
        };
        navBarHost.Paint += (_, e) =>
        {
            using var pen = new Pen(UiTheme.Border, 1f);
            e.Graphics.DrawLine(pen, 0, navBarHost.Height - 1, navBarHost.Width, navBarHost.Height - 1);
        };
        navBar.BackColor = UiTheme.Header;
        navBarHost.Controls.Add(navBar);

        // =====================================================================
        // 3. COLLAPSIBLE LEFT PROJECT EXPLORER SIDEBAR (236px — AxiomNode LeftSidebar)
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
        explorerSidebar.RowStyles.Add(new RowStyle(SizeType.Absolute, 86));

        var explorerHeader = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            BackColor = UiTheme.Rail,
            Padding = new Padding(12, 6, 8, 6),
            Margin = Padding.Empty
        };
        explorerHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        explorerHeader.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        explorerHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 32));
        explorerHeader.Paint += (_, e) =>
        {
            using var pen = new Pen(UiTheme.Border, 1f);
            e.Graphics.DrawLine(pen, 10, explorerHeader.Height - 1, explorerHeader.Width - 10, explorerHeader.Height - 1);
        };

        sidebarExplorerTitle = new Label
        {
            Text = "PROJECTS",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            ForeColor = UiTheme.TextMuted,
            BackColor = UiTheme.Rail,
            Font = UiTheme.Mono(8f, FontStyle.Bold)
        };
        sidebarProjectsCount = new Label
        {
            Text = "0",
            AutoSize = true,
            ForeColor = UiTheme.TextMuted,
            BackColor = UiTheme.Rail,
            Font = UiTheme.Mono(8f, FontStyle.Regular),
            Padding = new Padding(0, 6, 6, 0)
        };
        sidebarToggleButton = new ModernButton
        {
            Text = "«",
            Variant = ButtonVariant.Ghost,
            Compact = true,
            CornerRadius = 6,
            AutoSize = false,
            Size = new Size(28, 28),
            MinimumSize = new Size(28, 28),
            Margin = Padding.Empty,
            AccessibleName = "Toggle project explorer sidebar"
        };
        sidebarToggleButton.Click += (_, _) => ToggleExplorerSidebar();

        explorerHeader.Controls.Add(sidebarExplorerTitle, 0, 0);
        explorerHeader.Controls.Add(sidebarProjectsCount, 1, 0);
        explorerHeader.Controls.Add(sidebarToggleButton, 2, 0);
        explorerSidebar.Controls.Add(explorerHeader, 0, 0);

        sidebarProjectsList = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            BackColor = UiTheme.Rail,
            Padding = new Padding(8, 8, 8, 8)
        };
        NativeWindowChrome.ApplyDarkScrollbars(sidebarProjectsList, UiTheme.Current.Mode);
        sidebarProjectsList.SizeChanged += (_, _) =>
        {
            var w = Math.Max(140, sidebarProjectsList.ClientSize.Width - sidebarProjectsList.Padding.Horizontal - 4);
            foreach (Control item in sidebarProjectsList.Controls) item.Width = w;
        };
        explorerSidebar.Controls.Add(sidebarProjectsList, 0, 1);

        var observerWrap = new Panel { Dock = DockStyle.Fill, BackColor = UiTheme.Rail, Padding = new Padding(10, 6, 10, 12) };
        observerCard = new RoundedPanel
        {
            Dock = DockStyle.Fill,
            CornerRadius = 10,
            FillColor = UiTheme.Surface,
            BackColor = UiTheme.Surface,
            BorderColor = UiTheme.Border,
            Padding = new Padding(10, 8, 10, 8)
        };
        var dotPanel = new Panel { Location = new Point(10, 11), Size = new Size(12, 12), BackColor = UiTheme.Surface };
        dotPanel.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var glow = new SolidBrush(Color.FromArgb(65, UiTheme.Success));
            e.Graphics.FillEllipse(glow, 0, 0, 11, 11);
            using var dot = new SolidBrush(UiTheme.Success);
            e.Graphics.FillEllipse(dot, 3, 3, 5, 5);
        };
        observerTitleLabel = new Label
        {
            Text = "LOCAL OBSERVER",
            Location = new Point(26, 10),
            AutoSize = true,
            ForeColor = UiTheme.Navy,
            BackColor = UiTheme.Surface,
            Font = UiTheme.Mono(7.8f, FontStyle.Bold),
            AccessibleName = "Local workspace. Private and offline by default."
        };
        sidebarObserverStatus = new Label
        {
            Text = "active",
            Location = new Point(150, 10),
            AutoSize = true,
            ForeColor = UiTheme.Success,
            BackColor = UiTheme.Surface,
            Font = UiTheme.Mono(7.5f, FontStyle.Bold)
        };
        observerBodyLabel = new Label
        {
            Text = "SQLite · Private & offline",
            UseMnemonic = false,
            Location = new Point(10, 34),
            AutoSize = true,
            ForeColor = UiTheme.TextMuted,
            BackColor = UiTheme.Surface,
            Font = UiTheme.Caption(8f)
        };
        observerCard.Controls.Add(dotPanel);
        observerCard.Controls.Add(observerTitleLabel);
        observerCard.Controls.Add(sidebarObserverStatus);
        observerCard.Controls.Add(observerBodyLabel);
        observerWrap.Controls.Add(observerCard);
        explorerSidebar.Controls.Add(observerWrap, 0, 2);

        // =====================================================================
        // 4. MAIN WORKSPACE CONTENT AREA + COMPACT PAGE BANNER
        // =====================================================================
        pageBanner = new Panel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = UiTheme.Canvas,
            Padding = new Padding(20, 14, 20, 6)
        };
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
        pageHeading.Font = UiTheme.Heading(15f);
        pageHeading.ForeColor = UiTheme.Navy;
        pageHeading.BackColor = UiTheme.Canvas;
        pageHeading.Margin = new Padding(0, 0, 0, 2);
        pageSubtitle.Font = UiTheme.Caption(8.5f);
        pageSubtitle.ForeColor = UiTheme.Muted;
        pageSubtitle.BackColor = UiTheme.Canvas;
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

        AddPage("Workspace");
        AddPage("Prompt generator");
        AddPage("Dashboard");
        AddPage("Projects");
        AddPage("Tasks & milestones");
        AddPage("Knowledge & decisions");
        AddPage("Evidence & timeline");
        AddPage("Onboarding");
        AddPage("Backup & settings");
        tabs.SelectedIndexChanged += async (_, _) =>
        {
            UpdateChrome();
            ShowLoading();
            await RunAsync(RefreshCurrentPageAsync);
        };

        statusStrip.Renderer = new ModernStatusStripRenderer();
        statusStrip.BackColor = UiTheme.Header;
        statusStrip.Padding = new Padding(12, 3, 14, 3);
        status.ForeColor = UiTheme.Muted;
        status.Font = UiTheme.Mono(8f);
        statusStrip.Items.Add(status);
        statusStrip.Items.Add(activityIndicator);

        workspace = new Panel { Dock = DockStyle.Fill, BackColor = UiTheme.Canvas };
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
        Controls.Add(navBarHost);
        Controls.Add(topBar);
        Controls.Add(statusStrip);

        UpdateChrome();
        Shown += async (_, _) => await RunAsync(RefreshProjectsAsync);
    }

    private void ToggleExplorerSidebar()
    {
        sidebarCollapsed = !sidebarCollapsed;
        bodyGrid.ColumnStyles[0].Width = sidebarCollapsed ? 46 : 236;
        sidebarExplorerTitle.Visible = !sidebarCollapsed;
        sidebarProjectsCount.Visible = !sidebarCollapsed;
        sidebarProjectsList.Visible = !sidebarCollapsed;
        observerCard.Visible = !sidebarCollapsed;
        sidebarToggleButton.Text = sidebarCollapsed ? "»" : "«";
    }

    private void RenderSidebarProjects()
    {
        var p = UiTheme.Current;
        sidebarProjectsList.SuspendLayout();
        try
        {
            var old = sidebarProjectsList.Controls.Cast<Control>().ToArray();
            sidebarProjectsList.Controls.Clear();
            foreach (var c in old) c.Dispose();

            sidebarProjectsCount.Text = cachedProjects.Count.ToString(System.Globalization.CultureInfo.InvariantCulture);
            sidebarObserverStatus.Text = selectedProjectId.HasValue ? "active" : "idle";
            sidebarObserverStatus.ForeColor = selectedProjectId.HasValue ? p.Success : p.TextMuted;

            var rowW = Math.Max(140, sidebarProjectsList.ClientSize.Width - sidebarProjectsList.Padding.Horizontal - 4);
            if (cachedProjects.Count == 0)
            {
                sidebarProjectsList.Controls.Add(new Label
                {
                    Text = "No projects yet.\nOpen a folder or create one.",
                    Width = rowW,
                    Height = 46,
                    ForeColor = p.TextMuted,
                    BackColor = p.Rail,
                    Font = UiTheme.Caption(8f),
                    Padding = new Padding(6, 4, 4, 4)
                });
                return;
            }

            foreach (var project in cachedProjects.Take(20))
            {
                var isActive = selectedProjectId == project.Id;
                var row = new ModernButton
                {
                    Text = project.Name,
                    IconName = "Projects",
                    Variant = isActive ? ButtonVariant.Secondary : ButtonVariant.Ghost,
                    Compact = true,
                    CornerRadius = 6,
                    AutoSize = false,
                    Width = rowW,
                    Height = 32,
                    Margin = new Padding(0, 0, 0, 3),
                    AccessibleName = $"Switch to project {project.Name}"
                };
                if (isActive)
                    row.ForeColor = p.Accent;
                row.Click += (_, _) =>
                {
                    var match = projectSelector.Items.Cast<ProjectChoice>().FirstOrDefault(c => c.Id == project.Id);
                    if (match is not null) projectSelector.SelectedItem = match;
                };
                sidebarProjectsList.Controls.Add(row);
            }
        }
        finally
        {
            sidebarProjectsList.ResumeLayout();
        }
    }

    private async Task ToggleThemeAsync()
    {
        UiTheme.ToggleTheme();
        ApplyShellTheme();
        await RefreshCurrentPageAsync();
    }

    private void ApplyShellTheme()
    {
        var p = UiTheme.Current;
        UiTheme.ApplyWindowChrome(this);
        BackColor = p.Canvas;
        workspace.BackColor = p.Canvas;
        bodyGrid.BackColor = p.Canvas;
        pageBanner.BackColor = p.Canvas;
        foreach (Control c in pageBanner.Controls) c.BackColor = p.Canvas;
        pageHeading.ForeColor = p.TextPrimary;
        pageHeading.BackColor = p.Canvas;
        pageSubtitle.ForeColor = p.TextSecondary;
        pageSubtitle.BackColor = p.Canvas;

        topBar.BackColor = p.Header;
        foreach (Control c in topBar.Controls)
        {
            c.BackColor = p.Header;
            foreach (Control nested in c.Controls)
            {
                if (nested is FlowLayoutPanel or Panel or Label or PictureBox) nested.BackColor = p.Header;
                foreach (Control leaf in nested.Controls)
                    if (leaf is Label or PictureBox) leaf.BackColor = p.Header;
            }
        }
        brandTitleLabel.ForeColor = p.TextPrimary;
        breadcrumb.ForeColor = p.TextMuted;
        navBarHost.BackColor = p.Header;
        navBar.BackColor = p.Header;

        explorerSidebar.BackColor = p.Rail;
        foreach (Control c in explorerSidebar.Controls)
            if (c is Panel or TableLayoutPanel or FlowLayoutPanel) c.BackColor = p.Rail;
        sidebarExplorerTitle.ForeColor = p.TextMuted;
        sidebarExplorerTitle.BackColor = p.Rail;
        sidebarProjectsCount.ForeColor = p.TextMuted;
        sidebarProjectsCount.BackColor = p.Rail;
        sidebarProjectsList.BackColor = p.Rail;
        NativeWindowChrome.ApplyDarkScrollbars(sidebarProjectsList, p.Mode);

        observerCard.FillColor = p.Surface;
        observerCard.BackColor = p.Surface;
        observerCard.BorderColor = p.Border;
        foreach (Control c in observerCard.Controls) c.BackColor = p.Surface;
        observerTitleLabel.ForeColor = p.TextPrimary;
        observerBodyLabel.ForeColor = p.TextMuted;
        sidebarObserverStatus.ForeColor = selectedProjectId.HasValue ? p.Success : p.TextMuted;

        statusStrip.BackColor = p.Header;
        status.ForeColor = p.TextSecondary;

        projectSelectorFrame.RefreshTheme();
        refreshButton.RefreshTheme();
        quickNewTaskButton.RefreshTheme();
        sidebarToggleButton.RefreshTheme();
        themeToggleButton.IconName = p.Mode == ThemeMode.Dark ? "Sun" : "Moon";
        themeToggleButton.RefreshTheme();

        foreach (var page in pages.Values)
            page.BackColor = p.Canvas;
        foreach (var btn in navigationButtons.Values)
            btn.RefreshTheme();

        RenderSidebarProjects();
        topBar.Invalidate(true);
        navBarHost.Invalidate(true);
        explorerSidebar.Invalidate(true);
        statusStrip.Invalidate(true);
        UpdateChrome();
    }

    private void AddPage(string name)
    {
        var page = new TabPage(name) { Padding = new Padding(20, 8, 20, 16), BackColor = UiTheme.Canvas };
        pages.Add(name, page);
        tabs.TabPages.Add(page);

        var label = name switch
        {
            "Dashboard" => "Overview",
            "Workspace" => "Workspace",
            "Tasks & milestones" => "Board",
            "Knowledge & decisions" => "Memory",
            "Evidence & timeline" => "Timeline",
            "Prompt generator" => "AI Prompts",
            "Backup & settings" => "Settings",
            _ => name
        };

        var button = (ModernNavButton)UiTheme.Controls.CreateNavigationButton(label, NavigationIcon(name), $"Open {label}");
        button.Click += (_, _) => tabs.SelectedTab = page;
        navigationButtons.Add(name, button);
        navBar.Controls.Add(button);
    }

    private static string NavigationIcon(string pageName) => pageName switch
    {
        "Workspace" => "Workspace",
        "Dashboard" => "Overview",
        "Projects" => "Projects",
        "Tasks & milestones" => "Tasks",
        "Knowledge & decisions" => "Knowledge",
        "Evidence & timeline" => "Evidence",
        "Prompt generator" => "Prompt",
        "Onboarding" => "Onboarding",
        "Backup & settings" => "Settings",
        _ => throw new ArgumentOutOfRangeException(nameof(pageName), pageName, "Unknown navigation page.")
    };

    private void UpdateChrome()
    {
        var name = tabs.SelectedTab?.Text ?? "Dashboard";
        var project = (projectSelector.SelectedItem as ProjectChoice)?.Name ?? "Workspace";
        breadcrumb.Text = $"{project.ToUpperInvariant()}   /   {navigationButtons[name].Text.ToUpperInvariant()}";
        pageHeading.Text = name switch
        {
            "Dashboard" => "Project Overview",
            "Workspace" => "Context Center",
            "Tasks & milestones" => "Tasks & Milestones",
            "Knowledge & decisions" => "Memory & Decisions",
            "Evidence & timeline" => "Evidence & Timeline",
            "Prompt generator" => "AI Prompt Workspace",
            "Backup & settings" => "Backup & Settings",
            _ => name
        };
        pageSubtitle.Text = name switch
        {
            "Workspace" => "Open a folder, review the next task and pick up where you left off.",
            "Dashboard" => selectedProjectId is null ? "Start a new project or import an existing workspace." : "Live read model of progress, blockers, focus queue and recent activity.",
            "Projects" => "Create, search and manage your local SQLite project workspaces.",
            "Tasks & milestones" => "Plan milestones, move tasks across columns and explicitly verify completed work.",
            "Knowledge & decisions" => "Keep architectural notes, saved conversations and technical decisions together.",
            "Evidence & timeline" => "Inspect linked references and the chronological project activity stream.",
            "Prompt generator" => "Build a redacted local prompt draft and refine with Ollama or consented OpenAI.",
            "Onboarding" => "Generate a project brief, export context or safely import a workspace.",
            "Backup & settings" => "Protect local SQLite data and manage encrypted optional API credentials.",
            _ => string.Empty
        };

        foreach (var pair in navigationButtons)
            pair.Value.Active = pair.Key == name;
    }

    private Guid RequireProject() => selectedProjectId ?? throw new InvalidOperationException("Select or create a project first.");

    private async Task RunAsync(Func<Task> action)
    {
        if (IsDisposed) return;
        UseWaitCursor = true;
        status.Text = "Working...";
        activityIndicator.Visible = true;
        try
        {
            await action();
            status.Text = "Ready";
        }
        catch (Exception error)
        {
            status.Text = $"Failed: {error.Message}";
            MessageBox.Show(this, error.Message, "Project Brain Lite", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            UseWaitCursor = false;
            activityIndicator.Visible = false;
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
            projectSelector.Items.Clear();
            foreach (var project in projects)
                projectSelector.Items.Add(new ProjectChoice(project.Id, project.Name, project.Lifecycle.ToString()));
            if (projects.Count == 0)
            {
                projectSelector.Items.Add(new ProjectChoice(Guid.Empty, "No project selected", "Placeholder"));
                projectSelector.SelectedIndex = 0;
            }
            else
            {
                var index = projects.ToList().FindIndex(item => item.Id == previous);
                projectSelector.SelectedIndex = index >= 0 ? index : 0;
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
        if (tabs.SelectedTab is null) return;
        switch (tabs.SelectedTab.Text)
        {
            case "Workspace": await ShowWorkspaceAsync(); break;
            case "Dashboard": await ShowDashboardAsync(); break;
            case "Projects": await ShowProjectsAsync(); break;
            case "Tasks & milestones": await ShowPlanningAsync(); break;
            case "Knowledge & decisions": await ShowKnowledgeAsync(); break;
            case "Evidence & timeline": await ShowEvidenceAsync(); break;
            case "Prompt generator": await ShowPromptsAsync(); break;
            case "Onboarding": await ShowOnboardingAsync(); break;
            case "Backup & settings": await ShowSettingsAsync(); break;
        }
    }

    private TabPage Page(string name) => pages[name];

    private void ShowLoading()
    {
        if (tabs.SelectedTab is not { } page) return;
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
        layout.Controls.Add(new Label
        {
            Text = "Loading project workspace...",
            AutoSize = true,
            Anchor = AnchorStyles.Bottom,
            ForeColor = UiTheme.Muted,
            Font = UiTheme.Body(10.5f)
        }, 0, 0);
        layout.Controls.Add(new ProgressBar
        {
            Style = ProgressBarStyle.Marquee,
            MarqueeAnimationSpeed = 22,
            Width = 220,
            Height = 6,
            Anchor = AnchorStyles.Top,
            Margin = new Padding(0, 14, 0, 0)
        }, 0, 1);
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
        Padding = new Padding(0, 2, 0, 8),
        BackColor = UiTheme.Canvas,
        AccessibleName = "Page actions and filters"
    };

    private static Button Action(string text, Func<Task> handler, ButtonVariant? variant = null, string? icon = null)
    {
        var resolved = variant ?? UiTheme.InferVariant(text);
        var button = UiTheme.Button(text, resolved, icon);
        button.AccessibleName = text;
        button.Click += async (_, _) => await handler();
        return button;
    }

    private static DataGridView Grid() => UiTheme.Grid();

    private void Render(TabPage page, Control content, Control? toolbar = null)
    {
        if (tabs.SelectedTab != page)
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
            return new Label
            {
                Text = text,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                ForeColor = UiTheme.Muted,
                Font = UiTheme.Body(10.5f),
                BackColor = UiTheme.Canvas,
                AccessibleName = text
            };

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

        var emblem = new PictureBox
        {
            Image = UiTheme.BrandEmblem(52),
            Size = new Size(56, 56),
            Anchor = AnchorStyles.None,
            SizeMode = PictureBoxSizeMode.CenterImage,
            BackColor = p.Surface,
            AccessibleName = "Project workspace icon"
        };
        content.Controls.Add(emblem, 0, 0);

        content.Controls.Add(new Label
        {
            Text = "Open your project folder",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter,
            ForeColor = p.TextPrimary,
            BackColor = p.Surface,
            Font = UiTheme.Heading(19),
            AccessibleName = "Open your project folder"
        }, 0, 1);

        content.Controls.Add(new Label
        {
            Text = "Choose a repository folder to scan docs, track milestones, and prepare local AI handoff prompts.",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter,
            ForeColor = p.TextSecondary,
            BackColor = p.Surface,
            Font = UiTheme.Body(9.5f)
        }, 0, 2);

        var pills = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = p.Surface
        };
        var pill1 = UiTheme.Badge("Local SQLite", p.AccentSoft, p.Accent, showDot: true);
        var pill2 = UiTheme.Badge("Markdown Scanner", p.SuccessSoft, p.Success, showDot: true);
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
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            BackColor = p.Surface
        };
        var create = UiTheme.Button("Open project folder", ButtonVariant.Primary, "Open");
        create.AutoSize = false;
        create.Size = new Size(216, 42);
        create.Click += async (_, _) => await RunAsync(OpenWorkspaceFolderAsync);

        var import = UiTheme.Button("Import a project", ButtonVariant.Secondary, "Import");
        import.AutoSize = false;
        import.Size = new Size(192, 42);
        import.Click += (_, _) => tabs.SelectedTab = Page("Onboarding");

        actions.Controls.Add(create);
        actions.Controls.Add(import);
        actions.SizeChanged += (_, _) =>
        {
            var groupWidth = create.Width + import.Width + create.Margin.Horizontal + import.Margin.Horizontal;
            actions.Padding = new Padding(Math.Max(0, (actions.ClientSize.Width - groupWidth) / 2), 12, 0, 0);
        };
        content.Controls.Add(actions, 0, 4);

        card.Controls.Add(content);
        frame.Controls.Add(card, 0, 1);
        return frame;
    }

    private bool Confirm(string text) => MessageBox.Show(this, text, "Confirm action",
        MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes;

    private sealed record ProjectChoice(Guid Id, string Name, string Lifecycle)
    {
        public override string ToString() => Lifecycle == "Archived" ? $"{Name} (archived)" : Name;
    }

    private bool IsCurrent(TabPage page, Guid projectId) =>
        !IsDisposed && selectedProjectId == projectId && tabs.SelectedTab == page;

    private static SplitContainer VerticalSections()
    {
        var container = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Horizontal,
            BackColor = UiTheme.Canvas,
            SplitterWidth = 10,
            SplitterDistance = 190
        };
        container.Panel1.BackColor = UiTheme.Canvas;
        container.Panel2.BackColor = UiTheme.Canvas;
        container.SizeChanged += (_, _) =>
        {
            var available = container.ClientSize.Height - container.SplitterWidth;
            if (available >= 260)
                container.SplitterDistance = Math.Clamp((int)(available * 0.34), 130, available - 130);
        };
        return container;
    }
}
