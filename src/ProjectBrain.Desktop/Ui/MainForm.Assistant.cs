using DevExpress.XtraEditors;
using ProjectBrain.Application.AI;
using ProjectBrain.Desktop.Ui.Controls;
using ProjectBrain.Desktop.Ui.Theming;
using ProjectBrain.Infrastructure.AI;

namespace ProjectBrain.Desktop.Ui;

public sealed partial class MainForm
{
    private readonly Dictionary<Guid, List<AssistantTurn>> assistantHistory = new();

    private Task ShowAssistantAsync()
    {
        var page = Page("AI Assistant");
        if (selectedProjectId is not Guid id)
        {
            Render(page, Empty("Select a project to ask questions."));
            return Task.CompletedTask;
        }
        if (!assistantHistory.TryGetValue(id, out var history)) assistantHistory[id] = history = [];
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 6, BackColor = UiTheme.Current.Canvas };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        foreach (var size in new[] { SizeType.AutoSize, SizeType.AutoSize, SizeType.Percent, SizeType.Absolute, SizeType.AutoSize, SizeType.AutoSize })
            layout.RowStyles.Add(new RowStyle(size, size == SizeType.Percent ? 100 : size == SizeType.Absolute ? 74 : 0));

        var providers = Toolbar();
        var model = UiTheme.ComboBox("Assistant model", 350);
        model.Width = 235;
        const string cloud = "OpenAI · gpt-4.1-mini";
        void Models(IEnumerable<string> installed)
        {
            model.Properties.Items.Clear();
            foreach (var name in installed) model.Properties.Items.Add(name);
            model.Properties.Items.Add(cloud);
            var preferred = ReadPreferredOllamaModel();
            model.SelectedIndex = preferred != null && model.Properties.Items.Contains(preferred)
                ? model.Properties.Items.IndexOf(preferred) : model.Properties.Items.Count > 1 ? 0 : -1;
        }
        Models([ReadPreferredOllamaModel() ?? OllamaPromptEnhancer.DefaultModel]);
        var status = ToolNote("Local Ollama not tested. Cloud requests require a separate review.");
        status.Width = 680;
        providers.Controls.Add(model);
        var quick = Toolbar();
        var chat = new XtraScrollableControl
        {
            Dock = DockStyle.Fill,
            AccessibleName = "AI conversation",
            BackColor = UiTheme.Canvas,
            AutoScroll = true
        };
        var messages = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 1,
            BackColor = UiTheme.Canvas,
            Padding = new Padding(4)
        };
        messages.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        chat.Controls.Add(messages);
        var loading = UiTheme.Controls.CreateMarqueeProgressBar();
        loading.Visible = false;
        loading.Width = 108;
        loading.AccessibleName = "Waiting for provider";
        void Bubble(string author, string body, bool user)
        {
            var card = UiTheme.Card(new Padding(12, 6, 12, 8), user ? UiTheme.Accent : UiTheme.AiAccent, user);
            card.Margin = user ? new Padding(80, 4, 0, 4) : new Padding(0, 4, 48, 8);
            card.Dock = DockStyle.Top;
            var title = VisualProjectLabel(author, 9f, true, user ? UiTheme.Accent : UiTheme.AiAccent);
            title.Dock = DockStyle.Top;
            title.Height = 24;
            var text = UiTheme.MemoInput(readOnly: true);
            text.AccessibleName = author;
            text.Text = UiTheme.NormalizeLineEndings(body);
            text.Properties.WordWrap = true;
            text.Properties.Padding = Padding.Empty;
            text.Properties.ScrollBars = ScrollBars.None;
            text.Properties.BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder;
            text.Properties.Appearance.BackColor = card.BackColor;
            text.Properties.Appearance.Font = UiTheme.Body(10f);
            text.Dock = DockStyle.Fill;
            card.Controls.AddRange([text, title]);
            void Fit()
            {
                var size = TextRenderer.MeasureText(text.Text, text.Font, new Size(Math.Max(100, card.ClientSize.Width - 55), int.MaxValue),
                    TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
                text.Properties.ScrollBars = size.Height > 255 ? ScrollBars.Vertical : ScrollBars.None;
                card.Height = Math.Clamp(size.Height + 65, 94, 340);
            }
            card.SizeChanged += (_, _) => Fit();
            messages.Controls.Add(card);
            Fit();
        }
        var input = UiTheme.MemoInput(placeholder: "Ask about this project...");
        input.Dock = DockStyle.Fill;
        input.AccessibleName = "Project question";
        var commands = Toolbar();
        var replies = UiTheme.ComboBox("Response to save", 400);
        replies.Width = 200;
        CancellationTokenSource? running = null;
        string? lastQuestion = null;
        bool Current() => IsCurrent(page, id) && !layout.IsDisposed && layout.Visible;
        layout.Disposed += (_, _) => running?.Cancel();
        layout.VisibleChanged += (_, _) => { if (!layout.Visible) running?.Cancel(); };

        void RefreshHistory()
        {
            messages.SuspendLayout();
            while (messages.Controls.Count > 0) messages.Controls[0].Dispose();
            if (history.Count == 0)
                Bubble("Ask about this project", "Choose a quick action or enter a question. Verify AI suggestions before saving.", false);
            foreach (var turn in history)
            {
                Bubble("You", turn.Question, true);
                Bubble($"AI suggestion · {turn.Provider} / {turn.Model} · verify before saving", turn.Answer, false);
            }
            messages.ResumeLayout(true);
            chat.AutoScrollPosition = new Point(0, messages.Height);
            replies.Properties.Items.Clear();
            for (var n = 0; n < history.Count; n++)
                replies.Properties.Items.Add($"{n + 1}. {history[n].Question}");
            replies.SelectedIndex = history.Count - 1;
        }

        var cancel = Action("Cancel", () => { running?.Cancel(); return Task.CompletedTask; }, ButtonVariant.Secondary);
        cancel.Enabled = false;
        async Task QueryAsync(string? question)
        {
            if (running != null || !Current()) return;
            var probe = question == null;
            if (!probe && string.IsNullOrWhiteSpace(question)) { status.Text = "Enter a question first."; return; }
            var selected = model.SelectedItem?.ToString();
            if (!probe && selected == null) { status.Text = "Choose a model or test the local connection."; return; }
            using var source = new CancellationTokenSource();
            running = source;
            loading.Visible = cancel.Enabled = true;
            model.Enabled = quick.Enabled = false;
            try
            {
                if (probe)
                {
                    status.Text = "Checking local Ollama…";
                    source.CancelAfter(TimeSpan.FromSeconds(5));
                    var names = await services.ProjectAnalyst.ListInstalledModelsAsync(source.Token);
                    if (!Current()) return;
                    Models(names);
                    status.Text = names.Count == 0 ? "No local models returned. Check Ollama and retry." :
                        $"Ollama connected · {names.Count} local models available.";
                    return;
                }
                lastQuestion = question;
                status.Text = "Reading saved project records…";
                var context = await services.Assistant.ContextAsync(id, question!, new(), cancellationToken: source.Token);
                if (!Current()) return;
                var payload = ProjectAssistant.Question(id, question!, context, history);
                var external = selected == cloud;
                var modelName = external ? "gpt-4.1-mini" : selected!;
                if (external && !ConfirmExternalPrompt(payload, modelName))
                {
                    status.Text = "Cloud request declined. Nothing sent.";
                    return;
                }
                status.Text = $"Waiting for {modelName}…";
                var reply = await ProjectAssistant.AskAsync(id, question!, payload,
                    external ? services.AiEnhancer : services.LocalAi, modelName, true, source.Token);
                if (!Current()) return;
                history.Add(reply);
                if (history.Count > 20) history.RemoveAt(0);
                RefreshHistory();
                if (input.Text.Trim() == question) input.Text = "";
                status.Text = $"Received from {reply.Provider} · {reply.Model}. No memory saved.";
            }
            catch (OperationCanceledException)
            {
                if (Current()) status.Text = probe ? "Connection test cancelled or timed out." : "Cancelled. Retry when ready.";
            }
            catch (Exception ex) when (ex is InvalidOperationException or TimeoutException or AiPromptEnhancementException
                or InvalidDataException or System.Text.Json.JsonException or ArgumentException)
            {
                if (Current()) status.Text = ex is System.Text.Json.JsonException
                    ? "Invalid response from provider. Retry or switch model." : ex.Message;
            }
            finally
            {
                running = null;
                if (!layout.IsDisposed)
                {
                    loading.Visible = cancel.Enabled = false;
                    model.Enabled = quick.Enabled = true;
                }
            }
        }

        providers.Controls.Add(Action("Test connection", () => RunAsync(() => QueryAsync(null)), ButtonVariant.Secondary, "Refresh"));
        providers.Controls.Add(loading);
        input.ToolTip = "Ctrl+Enter sends your question";
        input.KeyDown += async (_, e) =>
        {
            if (e.KeyData != (Keys.Control | Keys.Enter)) return;
            e.SuppressKeyPress = true;
            await RunAsync(() => QueryAsync(input.Text.Trim()));
        };
        foreach (var text in new[] { "Summarize Project", "What Should I Do Next?", "Analyze Risks", "Suggest Solutions",
            "Generate Development Plan", "Explain Current Progress" })
            quick.Controls.Add(Action(text, () => RunAsync(() => QueryAsync(text)), ButtonVariant.Secondary));
        commands.Controls.Add(Action("Ask", () => RunAsync(() => QueryAsync(input.Text.Trim())), ButtonVariant.Primary, "Ollama"));
        commands.Controls.Add(cancel);
        commands.Controls.Add(Action("Retry", () => RunAsync(() => QueryAsync(lastQuestion ?? "")), ButtonVariant.Secondary, "Refresh"));
        commands.Controls.Add(replies);
        commands.Controls.Add(Action("Save as memory", () => RunAsync(async () =>
        {
            if (replies.SelectedIndex < 0 || !Current()) { status.Text = "Select a response first."; return; }
            var turn = history[replies.SelectedIndex];
            if (!Confirm($"Save AI response {replies.SelectedIndex + 1} as an unverified session memory in this project?")) return;
            await services.Assistant.SaveAsync(id, turn, true);
            if (Current()) status.Text = "Saved in Memory Center as an unverified AI suggestion.";
        }), ButtonVariant.Secondary, "Save"));
        layout.Controls.Add(providers, 0, 0);
        layout.Controls.Add(quick, 0, 1);
        layout.Controls.Add(chat, 0, 2);
        layout.Controls.Add(input, 0, 3);
        layout.Controls.Add(commands, 0, 4);
        layout.Controls.Add(status, 0, 5);
        Render(page, layout);
        RefreshHistory();
        return Task.CompletedTask;
    }
}
