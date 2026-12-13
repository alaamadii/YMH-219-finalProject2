using System.Drawing;
using ProjectBrain.Application.Projects;

namespace ProjectBrain.Desktop.Ui;

public sealed partial class MainForm : Form
{
    private static readonly string[] AllStatuses = ["All statuses"];
    private static readonly string[] NoMilestone = ["(None)"];
    private static readonly string[] ProjectEvidence = ["(Project)"];
    private readonly DesktopServices services;
    private readonly ComboBox projectSelector = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 300 };
    private readonly TabControl tabs = new() { Dock = DockStyle.Fill };
    private readonly ToolStripStatusLabel status = new("Ready");
    private readonly Dictionary<string, TabPage> pages = new();
    private Guid? selectedProjectId;
    private bool loadingProjects;
    private int projectRefreshVersion;
    private bool renderingPage;

    public Guid? SelectedProjectId => selectedProjectId;

    public MainForm(DesktopServices services)
    {
        this.services = services ?? throw new ArgumentNullException(nameof(services));
        Text = "Project Brain Lite";
        MinimumSize = new Size(1060, 700);
        Size = new Size(1280, 820);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 10);
        AutoScaleMode = AutoScaleMode.Dpi;

        var header = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 58,
            Padding = new Padding(12, 10, 12, 8),
            BackColor = Color.FromArgb(35, 51, 70),
            WrapContents = false
        };
        header.Controls.Add(new Label
        {
            Text = "PROJECT BRAIN LITE",
            ForeColor = Color.White,
            AutoSize = true,
            Font = new Font(Font, FontStyle.Bold),
            Margin = new Padding(0, 7, 24, 0)
        });
        header.Controls.Add(new Label { Text = "Project", ForeColor = Color.White, AutoSize = true, Margin = new Padding(0, 7, 8, 0) });
        header.Controls.Add(projectSelector);
        var refresh = new Button { Text = "Refresh", AutoSize = true, Margin = new Padding(12, 0, 0, 0) };
        refresh.Click += async (_, _) => await RunAsync(RefreshProjectsAsync);
        header.Controls.Add(refresh);
        projectSelector.SelectedIndexChanged += async (_, _) =>
        {
            if (loadingProjects) return;
            selectedProjectId = (projectSelector.SelectedItem as ProjectChoice)?.Id;
            await RunAsync(RefreshCurrentPageAsync);
        };

        AddPage("Dashboard");
        AddPage("Projects");
        AddPage("Tasks & milestones");
        AddPage("Knowledge & decisions");
        AddPage("Evidence & timeline");
        AddPage("Prompt generator");
        AddPage("Onboarding");
        AddPage("Backup & settings");
        tabs.SelectedIndexChanged += async (_, _) => await RunAsync(RefreshCurrentPageAsync);

        var statusStrip = new StatusStrip();
        statusStrip.Items.Add(status);
        Controls.Add(tabs);
        Controls.Add(header);
        Controls.Add(statusStrip);
        Shown += async (_, _) => await RunAsync(RefreshProjectsAsync);
    }

    private void AddPage(string name)
    {
        var page = new TabPage(name) { Padding = new Padding(14), BackColor = Color.White };
        pages.Add(name, page);
        tabs.TabPages.Add(page);
    }

    private Guid RequireProject() => selectedProjectId ?? throw new InvalidOperationException("Select or create a project first.");

    private async Task RunAsync(Func<Task> action)
    {
        if (IsDisposed) return;
        UseWaitCursor = true;
        status.Text = "Working…";
        try
        {
            await action();
            status.Text = "Ready";
        }
        catch (Exception error)
        {
            status.Text = "Operation failed";
            MessageBox.Show(this, error.Message, "Project Brain Lite", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally { UseWaitCursor = false; }
    }

    private async Task RefreshProjectsAsync()
    {
        var refreshVersion = ++projectRefreshVersion;
        var previous = selectedProjectId;
        var projects = await ReadPagesAsync(offset => services.Projects.SearchAsync(
            null, includeArchived: true, limit: 100, offset: offset));
        if (refreshVersion != projectRefreshVersion || IsDisposed) return;
        loadingProjects = true;
        try
        {
            projectSelector.Items.Clear();
            foreach (var project in projects)
                projectSelector.Items.Add(new ProjectChoice(project.Id, project.Name, project.Lifecycle.ToString()));
            var index = projects.ToList().FindIndex(item => item.Id == previous);
            projectSelector.SelectedIndex = index >= 0 ? index : projects.Count > 0 ? 0 : -1;
            selectedProjectId = (projectSelector.SelectedItem as ProjectChoice)?.Id;
        }
        finally { loadingProjects = false; }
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

    private static FlowLayoutPanel Toolbar() => new()
    {
        Dock = DockStyle.Top,
        Height = 84,
        WrapContents = true,
        FlowDirection = FlowDirection.LeftToRight,
        Padding = new Padding(0, 4, 0, 4)
    };

    private static Button Action(string text, Func<Task> handler)
    {
        var button = new Button { Text = text, AutoSize = true, Height = 32, Margin = new Padding(0, 0, 8, 0) };
        button.Click += async (_, _) => await handler();
        return button;
    }

    private static DataGridView Grid() => new()
    {
        Dock = DockStyle.Fill,
        ReadOnly = true,
        AllowUserToAddRows = false,
        AllowUserToDeleteRows = false,
        MultiSelect = false,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
        BackgroundColor = Color.White,
        BorderStyle = BorderStyle.FixedSingle,
        RowHeadersVisible = false
    };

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
            if (toolbar is not null) page.Controls.Add(toolbar);
            content.BringToFront();
            toolbar?.BringToFront();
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

    private static Label Empty(string text) => new()
    {
        Text = text,
        Dock = DockStyle.Fill,
        TextAlign = ContentAlignment.MiddleCenter,
        ForeColor = Color.DimGray,
        Font = new Font("Segoe UI", 12)
    };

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
        var container = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal };
        container.SizeChanged += (_, _) =>
        {
            if (container.Height > 300 && container.SplitterDistance < 100)
                container.SplitterDistance = container.Height / 2;
        };
        return container;
    }
}
