using System.Globalization;
using DevExpress.XtraEditors;
using ProjectBrain.Application.Projects;
using ProjectBrain.Desktop.Ui.Controls;
using ProjectBrain.Desktop.Ui.Theming;
using ProjectBrain.Domain.Projects;

namespace ProjectBrain.Desktop.Ui;

internal sealed class ProjectSetupWizard : XtraForm
{
    private static readonly string[] Steps = ["Basic information", "Technical details", "Scope", "Current status", "Review & save"];
    private readonly Dictionary<string, BaseEdit> editors = new();
    private readonly TableLayoutPanel fields = new() { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2 };
    private readonly XtraScrollableControl scroll = new() { Dock = DockStyle.Fill };
    private readonly LabelControl heading = new() { Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.None, Height = 56 };
    private readonly LabelControl message = new() { Dock = DockStyle.Bottom, AutoSizeMode = LabelAutoSizeMode.None, Height = 44 };
    private readonly SimpleButton back = UiTheme.Button("Back", ButtonVariant.Secondary);
    private readonly SimpleButton next = UiTheme.Button("Next", ButtonVariant.Primary);
    private readonly SimpleButton save = UiTheme.Button("Save", ButtonVariant.Primary, "Save");
    private readonly SavedSetup? original;
    private int step;

    public ProjectSetup Value { get; private set; }

    public ProjectSetupWizard(SavedSetup? existing = null)
    {
        original = existing;
        Value = existing?.Value ?? new("", "", ProjectDevelopmentPhase.Unknown, new());
        Text = existing == null ? "New project" : "Edit project";
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(790, 650);
        MinimumSize = new Size(550, 430);
        AutoScaleMode = AutoScaleMode.Dpi;
        Padding = new Padding(24, 8, 24, 16);
        BackColor = UiTheme.Current.Surface;
        Icon = UiTheme.AppIcon();
        Shown += (_, _) => UiTheme.FitWindow(this);
        HandleCreated += (_, _) => UiTheme.ApplyWindowChrome(this);
        message.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
        message.Appearance.Options.UseTextOptions = true;
        message.AccessibleName = "Step guidance and validation";
        heading.Appearance.Font = UiTheme.Heading(15);
        heading.Appearance.ForeColor = UiTheme.Current.TextPrimary;
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 185));
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        foreach (var (page, label, text, multiline) in Rows(Value))
        {
            BaseEdit editor;
            if (label == "Development phase")
            {
                var combo = UiTheme.ComboBox(label);
                combo.Properties.Items.AddRange(Enum.GetNames<ProjectDevelopmentPhase>());
                combo.SelectedItem = text;
                editor = combo;
            }
            else editor = multiline ? UiTheme.MemoInput(text) : UiTheme.TextInput(text);
            editor.AccessibleName = label;
            editor.Dock = DockStyle.Fill;
            editor.Margin = new Padding(4, 6, 4, 6);
            editors.Add(label, editor);
            var row = fields.RowCount++;
            fields.RowStyles.Add(new RowStyle(SizeType.Absolute, multiline ? 82 : 48));
            var caption = new LabelControl
            {
                Text = label == "Name" ? "Name *" : label,
                Tag = page,
                Margin = new Padding(0, 12, 0, 0)
            };
            caption.Appearance.ForeColor = UiTheme.Current.TextPrimary;
            editor.Tag = page;
            fields.Controls.Add(caption, 0, row);
            fields.Controls.Add(editor, 1, row);
        }
        scroll.Controls.Add(fields);
        var footer = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
        var cancel = UiTheme.Button("Cancel", ButtonVariant.Secondary);
        cancel.DialogResult = DialogResult.Cancel;
        CancelButton = cancel;
        footer.Controls.AddRange([save, next, back, cancel]);
        back.Click += (_, _) => ShowStep(step - 1);
        next.Click += (_, _) => Advance();
        save.Click += (_, _) => Advance();
        Controls.AddRange([scroll, message, footer, heading]);
        ShowStep(0);
    }

    private void ShowStep(int index)
    {
        step = index;
        var review = step == Steps.Length - 1;
        heading.Text = $"Step {step + 1} of {Steps.Length}   ·   {Steps[step]}";
        message.Appearance.ForeColor = UiTheme.Current.TextSecondary;
        message.Text = review ? "Review and edit any field before saving. Dates use YYYY-MM-DD."
            : "Only the project name is required. Dates use YYYY-MM-DD.";
        fields.SuspendLayout();
        foreach (Control control in fields.Controls)
        {
            var visible = review || (int)control.Tag! == step;
            fields.RowStyles[fields.GetRow(control)].Height = visible ? control is MemoEdit ? 82 : 48 : 0;
            control.Visible = visible;
        }
        fields.ResumeLayout(true);
        scroll.AutoScrollPosition = Point.Empty;
        back.Enabled = step > 0;
        save.Visible = review;
        next.Visible = !review;
        AcceptButton = review ? save : next;
        editors.Values.First(e => review || (int)e.Tag! == step).Select();
    }

    private void Advance()
    {
        string Read(string label) => editors[label].Text.Trim();
        DateOnly? Date(string label)
        {
            var text = Read(label);
            if (text.Length == 0) return null;
            if (DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                return date;
            throw new ArgumentException($"{label} must be a valid date in YYYY-MM-DD format.");
        }
        try
        {
            var phase = Enum.Parse<ProjectDevelopmentPhase>(Read("Development phase"));
            var details = new ProjectDetails(Read("Objectives"), Read("Project type"), Date("Start date"), Date("Deadline"),
                Read("Programming languages"), Read("Frameworks"), Read("Database"), Read("Architecture"), Read("Development tools"),
                Read("Requirements"), Read("Planned features"), Read("Completed features"), Read("Known problems"),
                Read("Constraints"), Read("Priorities"), Read("Current focus"), Read("Next objectives"));
            Value = new(Read("Name"), Read("Description"), phase, details);
            Value.Validate();
            if (original != null && phase != original.Value.Phase)
                ProjectDevelopmentPhaseState.Rehydrate(original.ProjectId, original.Value.Phase, DateTimeOffset.UtcNow).ChangePhase(phase);
            if (step < Steps.Length - 1) ShowStep(step + 1);
            else DialogResult = DialogResult.OK;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            message.Appearance.ForeColor = UiTheme.Current.Danger;
            message.Text = ex.Message;
        }
    }

    public static string Describe(ProjectSetup setup) => string.Join(Environment.NewLine + Environment.NewLine,
        Rows(setup).Where(r => !string.IsNullOrWhiteSpace(r.Text)).Select(r => $"{r.Label}: {r.Text}"));

    private static (int Page, string Label, string Text, bool Multiline)[] Rows(ProjectSetup setup)
    {
        var d = setup.Details;
        return [
            (0, "Name", setup.Name, false), (0, "Description", setup.Description, true),
            (0, "Objectives", d.Objectives, true), (0, "Project type", d.ProjectType, false),
            (0, "Start date", d.StartDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "", false),
            (0, "Deadline", d.Deadline?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "", false),
            (1, "Programming languages", d.Languages, false), (1, "Frameworks", d.Frameworks, false),
            (1, "Database", d.Database, false), (1, "Architecture", d.Architecture, true),
            (1, "Development tools", d.Tools, false), (2, "Requirements", d.Requirements, true),
            (2, "Planned features", d.PlannedFeatures, true), (2, "Completed features", d.CompletedFeatures, true),
            (2, "Known problems", d.KnownProblems, true), (2, "Constraints", d.Constraints, true),
            (3, "Development phase", setup.Phase.ToString(), false), (3, "Priorities", d.Priorities, true),
            (3, "Current focus", d.CurrentFocus, true), (3, "Next objectives", d.NextObjectives, true)
        ];
    }
}
