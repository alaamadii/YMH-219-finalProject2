using System.Drawing;
using DevExpress.LookAndFeel;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using ProjectBrain.Desktop.Ui.Controls;

namespace ProjectBrain.Desktop.Ui;

internal sealed class EntryDialog : XtraForm
{
    private readonly Dictionary<string, BaseEdit> fields = new();

    public EntryDialog(string title, params (string Label, string Value, bool Multiline)[] inputs)
    {
        var p = UiTheme.Current;
        Text = title;
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(600, Math.Min(760, 250 + inputs.Sum(item => item.Multiline ? 136 : 78)));
        MinimumSize = new Size(500, 300);
        Font = UiTheme.Body();
        AutoScaleMode = AutoScaleMode.Dpi;
        BackColor = p.Canvas;
        ForeColor = p.TextPrimary;
        Icon = UiTheme.AppIcon();
        Shown += (_, _) => UiTheme.FitWindow(this);
        HandleCreated += (_, _) => UiTheme.ApplyWindowChrome(this);

        var header = new PanelControl
        {
            Dock = DockStyle.Top,
            Height = 82,
            BorderStyle = BorderStyles.NoBorder,
            Padding = new Padding(24, 14, 24, 10)
        };
        header.LookAndFeel.UseDefaultLookAndFeel = false;
        header.LookAndFeel.Style = LookAndFeelStyle.Flat;
        header.Appearance.BackColor = p.Header;
        header.Appearance.Options.UseBackColor = true;
        header.Paint += (_, e) =>
        {
            using var pen = new Pen(p.Border, 1f);
            e.Graphics.DrawLine(pen, 0, header.Height - 1, header.Width, header.Height - 1);
        };
        header.Controls.Add(new LabelControl
        {
            Text = title,
            Location = new Point(24, 14),
            Appearance =
            {
                ForeColor = p.TextPrimary,
                Font = UiTheme.Heading(15),
                Options = { UseForeColor = true, UseFont = true }
            },
            AccessibleName = title
        });
        header.Controls.Add(new LabelControl
        {
            Text = title.Contains("project", StringComparison.OrdinalIgnoreCase)
                ? "Start with a clear name and purpose. You can refine details any time."
                : "Review the details below before saving.",
            Location = new Point(24, 46),
            Appearance =
            {
                ForeColor = p.TextSecondary,
                Font = UiTheme.Caption(8.5f),
                Options = { UseForeColor = true, UseFont = true }
            }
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
            layout.Controls.Add(new LabelControl
            {
                Text = input.Label,
                Dock = DockStyle.Fill,
                AutoSizeMode = LabelAutoSizeMode.None,
                Margin = new Padding(0, 4, 0, 2),
                Appearance =
                {
                    ForeColor = p.TextPrimary,
                    Font = UiTheme.Body(9.5f, FontStyle.Bold),
                    Options = { UseForeColor = true, UseFont = true }
                }
            });

            BaseEdit editor;
            if (input.Multiline)
            {
                var memo = UiTheme.MemoInput(input.Value);
                memo.AccessibleName = input.Label;
                memo.Dock = DockStyle.Fill;
                memo.Margin = new Padding(0, 0, 0, 12);
                editor = memo;
            }
            else
            {
                var textEdit = UiTheme.TextInput(input.Value, password: input.Label == "API key");
                textEdit.AccessibleName = input.Label;
                textEdit.Dock = DockStyle.Fill;
                textEdit.Margin = new Padding(0, 0, 0, 12);
                editor = textEdit;
            }

            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, input.Multiline ? 116 : 48));
            layout.Controls.Add(editor);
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
