using System.Drawing;

namespace ProjectBrain.Desktop.Ui.Controls;

public enum ButtonVariant
{
    Secondary,
    Primary,
    Ai,
    Success,
    Danger,
    Ghost
}

/// <summary>
/// Presentation factory abstraction so standard custom-rendered WinForms controls can be swapped
/// cleanly for a DevExpress WinForms adapter (SimpleButton, GridControl, XtraTabControl, TextEdit)
/// without modifying application workflows or form orchestration.
/// </summary>
internal interface IUiControlFactory
{
    Panel CreateCard(Padding? padding = null, Color? accentStripe = null, bool elevated = false);
    Button CreateButton(string text, ButtonVariant variant = ButtonVariant.Secondary, string? iconName = null);
    Button CreateNavigationButton(string label, string iconName, string accessibleName);
    Label CreateBadge(string text, Color foreground, Color background, bool showDot = false);
    DataGridView CreateDataGrid();
    Control CreateProgressBar(int value);
    Control CreateTextBoxFrame(TextBox textBox, string? leadingIcon = null);
    Control CreateRichTextFrame(RichTextBox richTextBox);
    Control CreateComboBoxFrame(ComboBox comboBox);
}
