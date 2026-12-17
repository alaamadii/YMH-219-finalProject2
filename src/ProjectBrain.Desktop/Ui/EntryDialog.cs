using System.Drawing;
using ProjectBrain.Desktop.Ui.Controls;

namespace ProjectBrain.Desktop.Ui;

internal sealed class EntryDialog : Form
{
    private readonly Dictionary<string, TextBox> fields = new();

    public EntryDialog(string title, params (string Label, string Value, bool Multiline)[] inputs)
    {
        var p = UiTheme.Current;
        Text = title;
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(600, Math.Min(760, 240 + inputs.Sum(item => item.Multiline ? 132 : 76)));
        MinimumSize = new Size(500, 300);
        Font = UiTheme.Body();
        AutoScaleMode = AutoScaleMode.Dpi;
        BackColor = p.Canvas;
        ForeColor = p.TextPrimary;
        Icon = UiTheme.AppIcon();
        HandleCreated += (_, _) => UiTheme.ApplyWindowChrome(this);

        var header = new Panel
        {
            Dock = DockStyle.Top,
            Height = 82,
            Padding = new Padding(24, 14, 24, 10),
            BackColor = p.Header
        };
        header.Paint += (_, e) =>
        {
            using var pen = new Pen(p.Border, 1f);
            e.Graphics.DrawLine(pen, 0, header.Height - 1, header.Width, header.Height - 1);
        };
        header.Controls.Add(new Label
        {
            Text = title,
            Location = new Point(24, 14),
            AutoSize = true,
            ForeColor = p.TextPrimary,
            BackColor = p.Header,
            Font = UiTheme.Heading(15),
            AccessibleName = title
        });
        header.Controls.Add(new Label
        {
            Text = title.Contains("project", StringComparison.OrdinalIgnoreCase)
                ? "Start with a clear name and purpose. You can refine details any time."
                : "Review the details below before saving.",
            Location = new Point(24, 46),
            AutoSize = true,
            ForeColor = p.TextSecondary,
            BackColor = p.Header,
            Font = UiTheme.Caption(8.5f)
        });

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            ColumnCount = 1,
            RowCount = inputs.Length * 2,
            Padding = new Padding(24, 16, 24, 16),
            BackColor = p.Canvas
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        foreach (var input in inputs)
        {
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
            layout.Controls.Add(new Label
            {
                Text = input.Label,
                Dock = DockStyle.Fill,
                ForeColor = p.TextPrimary,
                BackColor = p.Canvas,
                Font = UiTheme.Body(9.5f, FontStyle.Bold),
                Margin = new Padding(0, 4, 0, 2)
            });

            var editor = new TextBox
            {
                Text = input.Value,
                Multiline = input.Multiline,
                ScrollBars = input.Multiline ? ScrollBars.Vertical : ScrollBars.None,
                AccessibleName = input.Label,
                UseSystemPasswordChar = input.Label == "API key"
            };
            var frame = UiTheme.InputFrame(editor);
            frame.Dock = DockStyle.Fill;
            frame.Margin = new Padding(0, 0, 0, 12);

            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, input.Multiline ? 116 : 48));
            layout.Controls.Add(frame);
            fields.Add(input.Label, editor);
        }

        var footer = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 64,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(20, 14, 24, 10),
            BackColor = p.Header
        };
        footer.Paint += (_, e) =>
        {
            using var pen = new Pen(p.Border, 1f);
            e.Graphics.DrawLine(pen, 0, 0, footer.Width, 0);
        };

        var saveText = title.StartsWith("New project", StringComparison.OrdinalIgnoreCase) ? "Create project" : "Save";
        var save = UiTheme.Button(saveText, ButtonVariant.Primary, "Save");
        save.DialogResult = DialogResult.OK;
        var cancel = UiTheme.Button("Cancel", ButtonVariant.Secondary);
        cancel.DialogResult = DialogResult.Cancel;
        footer.Controls.Add(save);
        footer.Controls.Add(cancel);

        AcceptButton = save;
        CancelButton = cancel;
        Controls.Add(layout);
        Controls.Add(footer);
        Controls.Add(header);
        Shown += (_, _) => fields.Values.FirstOrDefault()?.Focus();
    }

    public string Value(string label) => fields[label].Text.Trim();
}
