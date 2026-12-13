using System.Drawing;

namespace ProjectBrain.Desktop.Ui;

internal sealed class EntryDialog : Form
{
    private readonly Dictionary<string, TextBox> fields = new();

    public EntryDialog(string title, params (string Label, string Value, bool Multiline)[] inputs)
    {
        Text = title;
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(540, Math.Min(650, 150 + inputs.Sum(item => item.Multiline ? 120 : 62)));
        MinimumSize = new Size(480, 250);
        Font = new Font("Segoe UI", 10);
        AutoScaleMode = AutoScaleMode.Dpi;

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, AutoScroll = true, ColumnCount = 1, Padding = new Padding(15) };
        foreach (var input in inputs)
        {
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.Controls.Add(new Label { Text = input.Label, AutoSize = true, Margin = new Padding(0, 8, 0, 3) });
            var editor = new TextBox
            {
                Text = input.Value,
                Dock = DockStyle.Top,
                Multiline = input.Multiline,
                Height = input.Multiline ? 85 : 28,
                ScrollBars = input.Multiline ? ScrollBars.Vertical : ScrollBars.None,
                AccessibleName = input.Label,
                UseSystemPasswordChar = input.Label == "API key"
            };
            layout.Controls.Add(editor);
            fields.Add(input.Label, editor);
        }
        var footer = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 50, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(10) };
        var save = new Button { Text = "Save", DialogResult = DialogResult.OK, AutoSize = true };
        var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, AutoSize = true };
        footer.Controls.Add(save);
        footer.Controls.Add(cancel);
        AcceptButton = save;
        CancelButton = cancel;
        Controls.Add(layout);
        Controls.Add(footer);
    }

    public string Value(string label) => fields[label].Text.Trim();
}
