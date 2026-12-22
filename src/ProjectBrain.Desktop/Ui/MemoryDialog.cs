using DevExpress.XtraEditors;
using ProjectBrain.Application.Knowledge;
using ProjectBrain.Application.Planning;
using ProjectBrain.Desktop.Ui.Controls;
using ProjectBrain.Desktop.Ui.Theming;

namespace ProjectBrain.Desktop.Ui;

internal sealed class MemoryDialog : XtraForm
{
    private sealed record Link(Guid? Id, string Label)
    {
        public override string ToString() => Label;
    }

    private readonly Func<MemoryDraft> read;
    public MemoryDraft Draft => read();

    public MemoryDialog(ProjectMemory? item, IReadOnlyList<ProjectMemory> memories,
        IReadOnlyList<TaskSnapshot> tasks, IReadOnlyList<MilestoneRecord> milestones)
    {
        Text = item == null ? "Quick Add Memory" : "Edit memory";
        Size = new Size(740, 690);
        MinimumSize = new Size(480, 400);
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.Dpi;
        BackColor = UiTheme.Current.Surface;
        Icon = UiTheme.AppIcon();
        Padding = new Padding(18);
        Shown += (_, _) => UiTheme.FitWindow(this);
        HandleCreated += (_, _) => UiTheme.ApplyWindowChrome(this);
        var value = item?.Value ?? new MemoryDraft("", "", new());
        var meta = value.Metadata;
        var scroll = new XtraScrollableControl { Dock = DockStyle.Fill };
        var form = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Dock = DockStyle.Top };
        form.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
        form.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        scroll.Controls.Add(form);
        T Field<T>(string label, T editor, int height = 42) where T : BaseEdit
        {
            var row = form.RowCount++;
            form.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
            var caption = new LabelControl { Text = label, Margin = new Padding(2, 10, 0, 0) };
            caption.Appearance.ForeColor = UiTheme.Current.TextPrimary;
            form.Controls.Add(caption, 0, row);
            editor.AccessibleName = label;
            editor.Dock = DockStyle.Fill;
            form.Controls.Add(editor, 1, row);
            return editor;
        }
        ComboBoxEdit SelectLink(string label, IEnumerable<Link> links, Guid? id)
        {
            var box = Field(label, UiTheme.ComboBox(label, 460));
            box.Properties.Items.Add(new Link(null, "None"));
            foreach (var link in links) box.Properties.Items.Add(link);
            var match = box.Properties.Items.Cast<Link>().FirstOrDefault(l => l.Id == id);
            if (match == null)
            {
                match = new Link(id, "Archived — restore or unlink");
                box.Properties.Items.Add(match);
            }
            box.SelectedItem = match;
            return box;
        }
        var title = Field("Title", UiTheme.TextInput(value.Title));
        var content = Field("Content", UiTheme.MemoInput(value.Content), 104);
        var category = Field("Category", UiTheme.ComboBox());
        foreach (var kind in Enum.GetValues<MemoryCategory>())
            if (item == null || (kind == MemoryCategory.Decision) == item.DecisionStatus.HasValue)
                category.Properties.Items.Add(kind);
        category.SelectedItem = meta.Category;
        var importance = Field("Importance", UiTheme.ComboBox());
        foreach (var level in Enum.GetValues<MemoryImportance>()) importance.Properties.Items.Add(level);
        importance.SelectedItem = meta.Importance;
        var pinned = Field("Pinned", new CheckEdit { Checked = meta.Pinned, Text = "Keep at top" });
        var tags = Field("Tags", UiTheme.TextInput(meta.Tags, "Comma-separated tags"));
        var task = SelectLink("Task", tasks.Select(t => new Link(t.Id, t.Title)), meta.TaskId);
        var milestone = SelectLink("Milestone", milestones.Select(m => new Link(m.Id, m.Title)), meta.MilestoneId);
        var solution = SelectLink("Solution", memories.Where(m => m.Value.Metadata.Category == MemoryCategory.Solution &&
            m.Id != item?.Id).Select(m => new Link(m.Id, m.Value.Title)), meta.SolutionId);
        var resolved = Field("Resolved", new CheckEdit { Checked = meta.Resolved, Text = "Problem resolved" });
        var rationale = Field("Rationale", UiTheme.MemoInput(value.Rationale), 84);
        var alternatives = Field("Alternatives", UiTheme.MemoInput(value.Alternatives), 74);
        var consequences = Field("Consequences", UiTheme.MemoInput(value.Consequences), 84);
        void ShowFields()
        {
            foreach (var editor in new BaseEdit[] { solution, resolved, rationale, alternatives, consequences })
            {
                var row = form.GetRow(editor);
                var visible = editor == solution || editor == resolved
                    ? category.SelectedItem is MemoryCategory.Problem : category.SelectedItem is MemoryCategory.Decision;
                form.RowStyles[row].Height = visible ? editor is MemoEdit ? 84 : 42 : 0;
                editor.Visible = visible;
                form.GetControlFromPosition(0, row)!.Visible = visible;
            }
        }
        category.SelectedIndexChanged += (_, _) => ShowFields();
        ShowFields();
        static Guid? Selected(ComboBoxEdit box) => (box.SelectedItem as Link)?.Id;
        read = () => new MemoryDraft(title.Text, content.Text,
            new((MemoryCategory)category.SelectedItem!, (MemoryImportance)importance.SelectedItem!, pinned.Checked,
                Selected(task), Selected(milestone), category.SelectedItem is MemoryCategory.Problem ? Selected(solution) : null,
                category.SelectedItem is MemoryCategory.Problem && resolved.Checked, tags.Text),
            rationale.Text, consequences.Text, alternatives.Text);
        var footer = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
        var save = UiTheme.Button("Save", ButtonVariant.Primary, "Save");
        var cancel = UiTheme.Button("Cancel", ButtonVariant.Secondary);
        save.DialogResult = DialogResult.OK;
        cancel.DialogResult = DialogResult.Cancel;
        AcceptButton = save;
        CancelButton = cancel;
        footer.Controls.AddRange([save, cancel]);
        Controls.AddRange([scroll, footer]);
    }
}
