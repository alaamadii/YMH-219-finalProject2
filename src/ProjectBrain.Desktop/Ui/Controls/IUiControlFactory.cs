using System.Drawing;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;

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
/// Centralized presentation factory abstraction backed by DevExpress WinForms controls.
/// Keeping all control creation behind this interface preserves clean room to customize
/// skins, styles, or alternative adapters without modifying workflows or form orchestration.
/// </summary>
internal interface IUiControlFactory
{
    PanelControl CreateCard(Padding? padding = null, Color? accentStripe = null, bool elevated = false);
    DevExpressButton CreateButton(string text, ButtonVariant variant = ButtonVariant.Secondary, string? iconName = null, bool compact = false);
    DevExpressNavButton CreateNavigationButton(string label, string iconName, string accessibleName);
    DevExpressBadge CreateBadge(string text, Color foreground, Color background, bool showDot = false);
    GridControl CreateDataGrid();
    ProgressBarControl CreateProgressBar(int value);
    MarqueeProgressBarControl CreateMarqueeProgressBar();
    TextEdit CreateTextEdit(string? text = null, string? placeholder = null, string? leadingIcon = null, bool password = false, bool readOnly = false);
    MemoEdit CreateMemoEdit(string? text = null, string? placeholder = null, bool readOnly = false, bool monospace = false);
    ComboBoxEdit CreateComboBox(string? accessibleName = null, int dropDownWidth = 0);
    SplitContainerControl CreateSplitContainer(bool horizontalLayout, int splitterPosition);
    DevExpressSubTabs CreateSubTabs();
}
