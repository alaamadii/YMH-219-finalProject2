using DevExpress.XtraBars.Navigation;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraTab;
using Microsoft.Data.Sqlite;
using ProjectBrain.Desktop;
using ProjectBrain.Desktop.Ui;
using ProjectBrain.Desktop.Ui.Theming;
using Xunit;

namespace ProjectBrain.Desktop.Tests;

public sealed class WinFormsSmokeTests
{
    static WinFormsSmokeTests()
    {
        System.Windows.Forms.Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
    }

    private static readonly string[] NavigationLinks = ["Show Kanban", "Show Milestones", "Open Tasks", "Open Reports"];
    private static readonly string[] GalleryPageNames =
    [
        "Workspace",
        "Dashboard",
        "Project Analyzer",
        "AI Assistant",
        "Projects",
        "Tasks & milestones",
        "Knowledge & decisions",
        "Evidence & timeline",
        "Prompt generator",
        "Onboarding",
        "Backup & settings"
    ];

    [Fact]
    public async Task ManualProject_CreateEditAndReopenWithoutRepository()
    {
        var root = Directory.CreateTempSubdirectory();
        var path = Path.Combine(root.FullName, "manual.db");
        Guid? saved = null;
        try
        {
            using (var services = await DesktopServices.CreateAsync(path))
                RunDesktop(services, false);
            Assert.NotNull(saved);
            Assert.False(Directory.Exists(Path.Combine(root.FullName, "search-index")));
            var preferences = Directory.CreateDirectory(path + ".workspace");
            var binding = Path.Combine(preferences.FullName, "project-folders.json");
            Assert.False(File.Exists(binding));
            await File.WriteAllTextAsync(binding, "{invalid");
            using var reopened = await DesktopServices.CreateAsync(path);
            var project = await reopened.Projects.GetAsync(saved.Value);
            Assert.Single(await reopened.Projects.SearchAsync(null));
            Assert.Equal("Edited", project.Name);
            Assert.Equal("Offline description", project.Description);
            RunDesktop(reopened, true);
            Assert.Equal("{invalid", await File.ReadAllTextAsync(binding));
        }
        finally { SqliteConnection.ClearAllPools(); root.Delete(true); }

        void RunDesktop(DesktopServices services, bool restart)
        {
            Exception? failure = null;
            var thread = new Thread(() =>
            {
                using var form = new MainForm(services);
                using var timer = new System.Windows.Forms.Timer { Interval = 120 };
                var stage = 0;
                var cancelled = false;
                var wentBack = false;
                var ticks = 0;
                timer.Tick += (_, _) =>
                {
                    try
                    {
                        if (++ticks > 100) throw new TimeoutException($"Manual workflow at {stage}: {form.StatusText}");
                        if (System.Windows.Forms.Application.OpenForms.OfType<ProjectSetupWizard>().FirstOrDefault() is { } dialog)
                        {
                            var inputs = Descendants<BaseEdit>(dialog);
                            var name = inputs.Single(c => c.AccessibleName == "Name");
                            if (!cancelled)
                            {
                                cancelled = true;
                                dialog.AcceptButton!.PerformClick();
                                Assert.True(name.Visible);
                                name.Text = "Discard me";
                                dialog.CancelButton!.PerformClick();
                                stage = 0;
                                return;
                            }
                            var review = dialog.AcceptButton is SimpleButton { Text: "Save" };
                            var database = inputs.Single(c => c.AccessibleName == "Database");
                            if (stage == 1 && database.Visible && !review && !wentBack)
                            {
                                database.Text = "SQLite";
                                wentBack = true;
                                Descendants<SimpleButton>(dialog).Single(b => b.Text == "Back").PerformClick();
                                Assert.True(name.Visible);
                                Assert.Equal("Manual", name.Text);
                                return;
                            }
                            if (name.Visible && !review)
                            {
                                name.Text = stage == 1 ? "Manual" : "Edited";
                                inputs.Single(c => c.AccessibleName == "Description").Text = "Offline description";
                            }
                            if (review)
                            {
                                Assert.Equal("SQLite", database.Text);
                                var focus = inputs.Single(c => c.AccessibleName == "Current focus");
                                if (stage == 1) focus.Text = "Verify offline setup";
                                else Assert.Equal("Verify offline setup", focus.Text);
                                stage++;
                            }
                            dialog.AcceptButton!.PerformClick();
                            return;
                        }
                        if (form.StatusText != "Ready") return;
                        var buttons = Descendants<SimpleButton>(form).Where(b => b.Visible);
                        if (restart)
                        {
                            if (!Descendants<MemoEdit>(form).Any(m => m.Text.Contains("Offline description", StringComparison.Ordinal))) return;
                            Assert.Equal(saved, form.SelectedProjectId);
                            Assert.Contains(Descendants<MemoEdit>(form), m => m.AccessibleName == "Project Details" &&
                                m.Text.Contains("Verify offline setup", StringComparison.Ordinal));
                            timer.Stop();
                            form.Close();
                        }
                        else if (stage == 0)
                        {
                            var create = Assert.Single(buttons, b => b.Text == "Create project");
                            stage++;
                            create.PerformClick();
                        }
                        else if (stage == 2 && form.SelectedProjectId.HasValue)
                        {
                            saved = form.SelectedProjectId;
                            var tabs = Descendants<XtraTabControl>(form).First();
                            stage++;
                            tabs.SelectedTabPage = tabs.TabPages.Cast<XtraTabPage>().Single(t => t.Text == "Projects");
                        }
                        else if (stage == 3 && buttons.FirstOrDefault(b => b.Text == "Edit current project") is { } edit)
                        {
                            stage = 4;
                            edit.PerformClick();
                        }
                        else if (stage == 5 && Descendants<ComboBoxEdit>(form).Any(c => c.AccessibleName == "Current project" && c.Text == "Edited"))
                        {
                            timer.Stop();
                            form.Close();
                        }
                    }
                    catch (Exception e) { failure = e; timer.Stop(); form.Close(); }
                };
                form.Shown += (_, _) => timer.Start();
                System.Windows.Forms.Application.Run(form);
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.IsBackground = true;
            thread.Start();
            Assert.True(thread.Join(TimeSpan.FromSeconds(25)), "Manual project workflow timed out.");
            Assert.True(failure == null, failure?.ToString());
        }
    }
    [Fact]
    public async Task Workspace_ReopensFolderAndGeneratesSuggestedTaskPrompt()
    {
        var root = Directory.CreateTempSubdirectory("brain-workspace-ui-");
        try
        {
            var path = Path.Combine(root.FullName, "workspace.db");
            using var services = await DesktopServices.CreateAsync(path);
            var project = await services.Projects.CreateAsync("Inventory");
            var folder = root.CreateSubdirectory("inventory");
            await File.WriteAllTextAsync(Path.Combine(folder.FullName, "README.md"), "# Next steps\n- [ ] Test inventory counts");
            await new ProjectBrain.Application.Folders.FolderBindingStore(path + ".workspace").ResolveAsync(folder.FullName, _ => Task.FromResult(project.Id));
            await services.Knowledge.CreateKnowledgeAsync(project.Id, "Note / Handoff", "Use integer counts");
            await services.Knowledge.CreateKnowledgeAsync(project.Id, "Conversation / Counts", "Developer: test empty inventory");
            string? failure = null;
            var thread = new Thread(() =>
            {
                try
                {
                    using var form = new MainForm(services);
                    Assert.IsAssignableFrom<XtraForm>(form);
                    Assert.NotEmpty(Descendants<AccordionControl>(form));

                    using var timer = new System.Windows.Forms.Timer { Interval = 100 };
                    var stage = -2;
                    var ticks = 0;
                    timer.Tick += (_, _) =>
                    {
                        try
                        {
                            if (++ticks > 120) throw new TimeoutException($"Workspace test stopped at {stage}.");
                            var tabs = Descendants<XtraTabControl>(form).First();
                            var page = tabs.SelectedTabPage!;
                            var buttons = Descendants<SimpleButton>(page).Where(b => b.Visible).ToList();
                            if (stage == -2 && buttons.FirstOrDefault(b => b.Text == "Pause scanning") is { } pause)
                            {
                                stage++;
                                pause.PerformClick();
                            }
                            else if (stage == -1 && buttons.FirstOrDefault(b => b.Text == "Resume scanning") is { } resume)
                            {
                                Assert.DoesNotContain(buttons, b => b.Text == "Quick Sync");
                                Assert.Contains(buttons, b => b.Text == "Manage tasks");
                                stage++;
                                resume.PerformClick();
                            }
                            else if (stage == 0 && buttons.FirstOrDefault(b => b.Text == "Add to tasks") is { } add)
                            {
                                stage++;
                                add.PerformClick();
                            }
                            else if (stage == 1 && buttons.FirstOrDefault(b => b.Text == "Draft Codex prompt") is { } draft)
                            {
                                Assert.Equal("Workspace", page.Text);
                                Assert.Contains(Descendants<MemoEdit>(page), box => box.Text.Contains("Use integer counts", StringComparison.Ordinal));
                                Capture(form, "workspace-wide");
                                form.Size = new Size(1000, 700);
                                Capture(form, "workspace-compact");
                                stage++;
                                draft.PerformClick();
                            }
                            else if (stage == 2 && Descendants<MemoEdit>(page).Any(box => box.Text.Contains("README.md:2", StringComparison.Ordinal)))
                            {
                                Assert.Contains(Descendants<MemoEdit>(page), box => box.Text.Contains("Task: Test inventory counts", StringComparison.Ordinal));
                                Capture(form, "prompt-compact");
                                stage++;
                                tabs.SelectedTabPage = tabs.TabPages.Cast<XtraTabPage>().Single(p => p.Text == "Knowledge & decisions");
                            }
                            else if (stage == 3 && Descendants<XtraTabControl>(page).FirstOrDefault(t => t.TabPages.Count == 3) is { } library)
                            {
                                Assert.NotEmpty(Descendants<GridControl>(page));
                                Assert.Contains(Descendants<GridControl>(page), grid => grid.AccessibleName == "Memory Center");
                                stage = 30;
                                buttons.Single(b => b.Text == "Quick Add Memory").PerformClick();
                            }
                            else if (stage == 30 && System.Windows.Forms.Application.OpenForms.OfType<MemoryDialog>().FirstOrDefault() is { } editor)
                            {
                                var fields = Descendants<BaseEdit>(editor);
                                fields.Single(f => f.AccessibleName == "Title").Text = "Review counts";
                                fields.Single(f => f.AccessibleName == "Content").Text = "Check zero count";
                                fields.Single(f => f.AccessibleName == "Tags").Text = "inventory";
                                ((ComboBoxEdit)fields.Single(f => f.AccessibleName == "Category")).SelectedIndex = 2;
                                ((CheckEdit)fields.Single(f => f.AccessibleName == "Pinned")).Checked = true;
                                stage = 31;
                                editor.AcceptButton!.PerformClick();
                            }
                            else if (stage == 31 && Descendants<MemoEdit>(page).Any(m => m.Text.Contains("Check zero count", StringComparison.Ordinal)))
                            {
                                stage = 4;
                                Descendants<XtraTabControl>(page).Single(t => t.TabPages.Count == 3).SelectedTabPageIndex = 1;
                            }
                            else if (stage == 4 && Descendants<MemoEdit>(page).Any(box => box.Text.Contains("Developer: test empty inventory", StringComparison.Ordinal)))
                            {
                                stage++;
                                tabs.SelectedTabPage = tabs.TabPages.Cast<XtraTabPage>().Single(p => p.Text == "Dashboard");
                            }
                            else if (stage == 5 && buttons.Any(b => b.Text == "Refresh dashboard"))
                            {
                                Assert.Contains(Descendants<LabelControl>(page), label => label.Text.Contains("README.md:2", StringComparison.Ordinal));
                                Assert.Contains(Descendants<LabelControl>(page), label => label.Text.Contains("Test inventory counts", StringComparison.Ordinal));
                                Assert.NotEmpty(Descendants<ProgressBarControl>(page));
                                timer.Stop();
                                form.Close();
                            }
                        }
                        catch (Exception error) { failure = error.ToString(); timer.Stop(); form.Close(); }
                    };
                    form.Shown += (_, _) => timer.Start();
                    System.Windows.Forms.Application.Run(form);
                }
                catch (Exception e) { failure = e.ToString(); }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.IsBackground = true;
            thread.Start();
            Assert.True(thread.Join(TimeSpan.FromSeconds(20)));
            Assert.Null(failure);
            var saved = await services.Planning.ListTasksAsync(project.Id);
            Assert.Contains(saved, task => task.Title == "Test inventory counts" && task.Description.Contains("README.md:2", StringComparison.Ordinal));
        }
        finally { SqliteConnection.ClearAllPools(); root.Delete(true); }

        static void Capture(Form form, string name)
        {
            var destination = Environment.GetEnvironmentVariable("PROJECTBRAIN_UI_CAPTURE");
            if (string.IsNullOrEmpty(destination)) return;
            Directory.CreateDirectory(destination);
            using var image = new Bitmap(form.Width, form.Height);
            form.DrawToBitmap(image, form.ClientRectangle with { Width = form.Width, Height = form.Height });
            image.Save(Path.Combine(destination, name + ".png"));
        }
    }

    [Fact]
    public async Task MainForm_OffersImportBeforeAnyProjectExists()
    {
        var root = Path.Combine(Path.GetTempPath(), "projectbrain-empty-ui-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            using var services = await DesktopServices.CreateAsync(Path.Combine(root, "workspace.db"));
            string? failure = null;
            var thread = new Thread(() =>
            {
                try
                {
                    using var form = new MainForm(services);
                    var navigation = Descendants<SimpleButton>(form)
                        .Where(button => button.AccessibleName?.StartsWith("Open ", StringComparison.Ordinal) == true)
                        .ToArray();
                    if (navigation.Length != 11 || navigation.Any(button => button.ImageOptions.Image is null))
                        throw new InvalidOperationException("Every DevExpress navigation item should expose a vector icon.");
                    var tabs = Descendants<XtraTabControl>(form).Single(tab => tab.TabPages.Count == 11 && tab.TabPages.Cast<XtraTabPage>().Any(page => page.Text == "Dashboard"));
                    using var timer = new System.Windows.Forms.Timer { Interval = 100 };
                    var ticks = 0;
                    timer.Tick += (_, _) =>
                    {
                        try
                        {
                            if (++ticks > 60) throw new TimeoutException("Import action did not appear.");
                            if (tabs.SelectedTabPage is { Text: "Workspace" } landing &&
                                Descendants<SimpleButton>(landing).Any(b => b.Visible && b.Text == "Open project folder"))
                            {
                                tabs.SelectedTabPage = tabs.TabPages.Cast<XtraTabPage>().Single(p => p.Text == "Onboarding");
                            }
                            if (tabs.SelectedTabPage is { } page &&
                                Descendants<SimpleButton>(page).Any(button => button.Text.Contains("Choose JSON file", StringComparison.OrdinalIgnoreCase)))
                            {
                                timer.Stop();
                                form.Close();
                            }
                        }
                        catch (Exception exception)
                        {
                            failure = exception.Message;
                            timer.Stop();
                            form.Close();
                        }
                    };
                    form.Shown += (_, _) => timer.Start();
                    System.Windows.Forms.Application.Run(form);
                }
                catch (Exception exception) { failure = exception.ToString(); }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.IsBackground = true;
            thread.Start();
            Assert.True(thread.Join(TimeSpan.FromSeconds(15)), "Desktop form did not close within 15 seconds.");
            Assert.Null(failure);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task MainForm_OpensAndSwitchesProjectScopedTaskViews()
    {
        var root = Path.Combine(Path.GetTempPath(), "projectbrain-ui-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            using var services = await DesktopServices.CreateAsync(Path.Combine(root, "workspace.db"));
            var first = await services.Projects.CreateAsync("Alpha project");
            _ = await services.Projects.CreateAsync("Beta project");
            var alphaTask = await services.Planning.CreateTaskAsync(first.Id, "Alpha only task - verify the registration workflow and onboarding checklist for a new project");

            string? failure = null;
            var thread = new Thread(() =>
            {
                try
                {
                    using var form = new MainForm(services);
                    var selector = Descendants<ComboBoxEdit>(form).Single(combo => combo.AccessibleName == "Current project");
                    var tabs = Descendants<XtraTabControl>(form).Single(tab => tab.TabPages.Count == 11 && tab.TabPages.Cast<XtraTabPage>().Any(page => page.Text == "Dashboard"));
                    var stage = 0;
                    var ticks = 0;
                    using var timer = new System.Windows.Forms.Timer { Interval = 100 };
                    timer.Tick += (_, _) =>
                    {
                        try
                        {
                            if (++ticks > 100)
                            {
                                var count = tabs.SelectedTabPage is { } page ? Descendants<SimpleButton>(page).Count(button => button.Tag is Guid) : 0;
                                throw new TimeoutException($"s={stage},alpha={form.SelectedProjectId == first.Id},busy={form.StatusText},loaded={tabs.SelectedTabPage?.Tag},data={count}");
                            }
                            if (stage == 0 && selector.Properties.Items.Count == 2 && selector.SelectedIndex >= 0 && form.StatusText == "Ready")
                            {
                                selector.SelectedIndex = 1;
                                tabs.SelectedTabPage = tabs.TabPages.Cast<XtraTabPage>()
                                    .Single(page => page.Text == "Tasks & milestones");
                                stage = 1;
                            }
                            else if (stage == 1 && tabs.SelectedTabPage is { } beta &&
                                     Descendants<SimpleButton>(beta).All(button => button.Tag is not Guid))
                            {
                                Assert.NotEmpty(Descendants<GridControl>(beta));
                                selector.SelectedIndex = 0;
                                stage = 2;
                            }
                            else if (stage == 2 && tabs.SelectedTabPage is { } alpha &&
                                     Descendants<SimpleButton>(alpha).Count(button => button.Tag is Guid) == 1)
                            {
                                var lanes = Descendants<FlowLayoutPanel>(alpha).Where(c => c.AllowDrop).ToArray();
                                Assert.Equal(5, lanes.Length);
                                var target = lanes.Single(c => c.AccessibleName == "Backlog");
                                var data = new DataObject("ProjectBrain.Task", alphaTask.Id.ToString());
                                var drag = new DragEventArgs(data, 0, 0, 0, DragDropEffects.Move, DragDropEffects.None);
                                stage = 3;
                                typeof(Control).GetMethod("OnDragDrop", System.Reflection.BindingFlags.NonPublic |
                                    System.Reflection.BindingFlags.Instance)!.Invoke(target, [drag]);
                            }
                            else if (stage == 3 && form.StatusText == "Ready" && tabs.SelectedTabPage is { } board &&
                                Descendants<FlowLayoutPanel>(board).Any(c => c.AccessibleName == "Backlog" &&
                                    Descendants<SimpleButton>(c).Any(b => b.Tag is Guid id && id == alphaTask.Id)))
                            {
                                stage = 4;
                                Descendants<SimpleButton>(board).Single(b => b.Text == "Task list").PerformClick();
                            }
                            else if (stage == 4 && tabs.SelectedTabPage is { } list &&
                                Descendants<GridControl>(list).FirstOrDefault(g => g.AccessibleName == "Task list") is { } grid)
                            {
                                Assert.Equal(1, ((DevExpress.XtraGrid.Views.Grid.GridView)grid.MainView).DataRowCount);
                                var view = (DevExpress.XtraGrid.Views.Grid.GridView)grid.MainView;
                                Assert.True(view.OptionsView.RowAutoHeight);
                                Assert.False(view.OptionsView.ColumnAutoWidth);
                                Assert.True(view.Columns["Title"].Width > view.Columns["Priority"].Width);
                                var tools = Descendants<SimpleButton>(list).Single(b => b.Text == "Grid tools");
                                tools.PerformClick();
                                Assert.True(view.OptionsView.ShowGroupPanel && view.OptionsView.ShowAutoFilterRow);
                                tools.PerformClick();
                                Assert.False(view.OptionsView.ShowGroupPanel || view.OptionsView.ShowAutoFilterRow);
                                if (Environment.GetEnvironmentVariable("PROJECTBRAIN_UI_CAPTURE") is { Length: > 0 } output)
                                {
                                    Directory.CreateDirectory(output);
                                    form.WindowState = FormWindowState.Normal;
                                    foreach (var size in new[] { new Size(1366, 768), new Size(1920, 1080) })
                                    {
                                        form.Size = size;
                                        form.Refresh();
                                        using var bitmap = new Bitmap(form.Width, form.Height);
                                        form.DrawToBitmap(bitmap, new Rectangle(Point.Empty, form.Size));
                                        bitmap.Save(Path.Combine(output, $"tasks-{size.Width}.png"));
                                    }
                                }
                                stage = 5;
                                Descendants<SimpleButton>(list).Single(b => b.Text == "Kanban").PerformClick();
                            }
                            else if (stage == 5 && tabs.SelectedTabPage is { } restored &&
                                Descendants<SimpleButton>(restored).Any(b => b.Tag is Guid id && id == alphaTask.Id))
                            {
                                timer.Stop();
                                form.Close();
                            }
                        }
                        catch (Exception exception)
                        {
                            failure = exception.Message;
                            timer.Stop();
                            form.Close();
                        }
                    };
                    form.Shown += (_, _) => timer.Start();
                    System.Windows.Forms.Application.Run(form);
                }
                catch (Exception exception) { failure = exception.ToString(); }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.IsBackground = true;
            thread.Start();
            Assert.True(thread.Join(TimeSpan.FromSeconds(18)), "Desktop form did not close within 18 seconds.");
            Assert.Null(failure);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task MainForm_TraversesAllViewsAndTogglesThemeCleanly()
    {
        var root = Directory.CreateTempSubdirectory("brain-all-pages-ui-");
        try
        {
            var path = Path.Combine(root.FullName, "workspace.db");
            using var services = await DesktopServices.CreateAsync(path);
            var project = await services.Projects.CreateAsync("Debt Manager SaaS", "Track recurring obligations, milestones, and technical decisions locally.");
            _ = await services.Projects.CreateAsync("Campus Library", "Book lending and automated overdue tracking.");
            var folder = root.CreateSubdirectory("debt-manager");
            await File.WriteAllTextAsync(Path.Combine(folder.FullName, "README.md"), "# Debt Manager SaaS\n## Requirements\n- JWT authentication with refresh token rotation\n## Next steps\n- [ ] Implement JWT refresh token rotation\n- [ ] Add database backup validation");
            await new ProjectBrain.Application.Folders.FolderBindingStore(path + ".workspace").ResolveAsync(folder.FullName, _ => Task.FromResult(project.Id));

            var m1 = await services.Planning.CreateMilestoneAsync(project.Id, "M1 Authentication Core", "Login, JWT, and refresh tokens", DateTimeOffset.UtcNow.AddDays(10));
            _ = await services.Planning.CreateMilestoneAsync(project.Id, "M2 Dashboard Analytics", "Summary KPIs and charts", DateTimeOffset.UtcNow.AddDays(24));
            var t1 = await services.Planning.CreateTaskAsync(project.Id, "JWT Authentication", "Implement access & refresh tokens", ProjectBrain.Domain.Planning.TaskPriority.Critical, DateTimeOffset.UtcNow.AddDays(4), m1.Id);
            var t2 = await services.Planning.CreateTaskAsync(project.Id, "Dashboard UI Polish", "Modernize cards and KPIs", ProjectBrain.Domain.Planning.TaskPriority.High, DateTimeOffset.UtcNow.AddDays(6), m1.Id);
            await services.Planning.ChangeTaskStatusAsync(project.Id, t2.Id, t2.Revision, ProjectBrain.Domain.Planning.TaskStatus.InProgress, null);
            var t3 = await services.Planning.CreateTaskAsync(project.Id, "Redis Rate Limiter", "Wait for staging secret policy", ProjectBrain.Domain.Planning.TaskPriority.Medium, null, m1.Id);
            await services.Planning.ChangeTaskStatusAsync(project.Id, t3.Id, t3.Revision, ProjectBrain.Domain.Planning.TaskStatus.Blocked, "Awaiting security review");
            var t4 = await services.Planning.CreateTaskAsync(project.Id, "SQLite Migrations", "Complete schema & indexes", ProjectBrain.Domain.Planning.TaskPriority.High, null, m1.Id);
            t4 = await services.Planning.ChangeTaskStatusAsync(project.Id, t4.Id, t4.Revision, ProjectBrain.Domain.Planning.TaskStatus.InProgress, null);
            t4 = await services.Planning.ChangeTaskStatusAsync(project.Id, t4.Id, t4.Revision, ProjectBrain.Domain.Planning.TaskStatus.Completed, null);
            var t5 = await services.Planning.CreateTaskAsync(project.Id, "Repository Setup", "Initial solution and CI pipeline", ProjectBrain.Domain.Planning.TaskPriority.Low, null, m1.Id);
            t5 = await services.Planning.ChangeTaskStatusAsync(project.Id, t5.Id, t5.Revision, ProjectBrain.Domain.Planning.TaskStatus.InProgress, null);
            t5 = await services.Planning.ChangeTaskStatusAsync(project.Id, t5.Id, t5.Revision, ProjectBrain.Domain.Planning.TaskStatus.Completed, null);
            await services.Planning.ChangeTaskStatusAsync(project.Id, t5.Id, t5.Revision, ProjectBrain.Domain.Planning.TaskStatus.Verified, null);

            await services.Knowledge.CreateKnowledgeAsync(project.Id, "Note / Auth Architecture", "Use short-lived access tokens (15m) with rotating refresh tokens stored hashed.");
            await services.Knowledge.CreateKnowledgeAsync(project.Id, "Conversation / Token Rotation", "Reviewed rotation reuse detection strategy.");
            await services.Knowledge.CreateDecisionAsync(project.Id, "Use SQLite with EF Core", "Single-user local desktop app", "Zero setup, transactional, reliable local backups", "PostgreSQL, MySQL", "Requires local backup workflow");
            await services.Knowledge.AddEvidenceAsync(project.Id, ProjectBrain.Domain.Knowledge.EvidenceKind.PullRequest, "PR #24 — Auth & JWT middleware", "https://github.com/example/debt-manager/pull/24", t1.Id);
            await services.Knowledge.AddEvidenceAsync(project.Id, ProjectBrain.Domain.Knowledge.EvidenceKind.Commit, "Commit a1b2c3d — Initial migrations", "https://github.com/example/debt-manager/commit/a1b2c3d", t4.Id);

            string? failure = null;
            var thread = new Thread(() =>
            {
                try
                {
                    using var form = new MainForm(services);
                    form.Shown += (_, _) => form.Size = new Size(1366, 768);
                    var live = Environment.GetEnvironmentVariable("PROJECTBRAIN_LIVE_UI") == "1";
                    var inferenceStep = 0;
                    var pageNames = GalleryPageNames;
                    var refreshed = false;
                    var step = 0;
                    var waitTicks = 0;
                    var ticks = 0;
                    using var timer = new System.Windows.Forms.Timer { Interval = 120 };
                    timer.Tick += (_, _) =>
                    {
                        try
                        {
                            if (++ticks > 160) throw new TimeoutException($"Gallery traversal timed out at step {step}.");
                            if (form.StatusText != "Ready") return;
                            if (++waitTicks < 2) return;
                            waitTicks = 0;

                            var tabs = Descendants<XtraTabControl>(form).Single(tab => tab.TabPages.Count == 11 && tab.TabPages.Cast<XtraTabPage>().Any(page => page.Text == "Dashboard"));
                            var selector = Descendants<ComboBoxEdit>(form).Single(c => c.AccessibleName == "Current project");
                            if (selector.SelectedItem?.ToString() != "Debt Manager SaaS")
                            {
                                var idx = selector.Properties.Items.Cast<object>().ToList().FindIndex(i => i.ToString() == "Debt Manager SaaS");
                                if (idx >= 0) { selector.SelectedIndex = idx; return; }
                            }
                            if (step < pageNames.Length)
                            {
                                var currentName = pageNames[step];
                                if (tabs.SelectedTabPage?.Text != currentName)
                                {
                                    tabs.SelectedTabPage = tabs.TabPages.Cast<XtraTabPage>().Single(p => p.Text == currentName);
                                    return;
                                }
                                if (currentName == "Dashboard")
                                {
                                    Assert.Contains(Descendants<SparklineEdit>(form), chart => chart.Visible && chart.AccessibleName == "Tasks by status");
                                    foreach (var name in NavigationLinks)
                                        Assert.Contains(Descendants<SimpleButton>(form), b => b.AccessibleName == name && b.Visible);
                                }
                                if (currentName == "AI Assistant" && live)
                                {
                                    if (inferenceStep == 0)
                                    {
                                        Descendants<SimpleButton>(form).Single(b => b.Visible && b.Text == "Test connection").PerformClick();
                                        inferenceStep++;
                                        return;
                                    }
                                    if (inferenceStep == 1)
                                    {
                                        var models = Descendants<ComboBoxEdit>(form).Single(c => c.AccessibleName == "Assistant model");
                                        models.SelectedIndex = models.Properties.Items.IndexOf("qwen2.5:1.5b");
                                        Assert.True(models.SelectedIndex >= 0);
                                        Descendants<MemoEdit>(form).Single(m => m.AccessibleName == "Project question").Text =
                                            "What is the project name? Reply with the name only.";
                                        Descendants<SimpleButton>(form).Single(b => b.Visible && b.Text == "Ask").PerformClick();
                                        inferenceStep++;
                                        return;
                                    }
                                    Assert.Contains(Descendants<MemoEdit>(form), m => m.AccessibleName?.StartsWith("AI suggestion", StringComparison.Ordinal) == true
                                        && m.Text.Contains("Debt Manager", StringComparison.OrdinalIgnoreCase));
                                }
                                if (currentName == "AI Assistant")
                                {
                                    Assert.Contains(Descendants<SimpleButton>(form), b => b.Visible && b.Text == "Summarize Project");
                                    Assert.Contains(Descendants<SimpleButton>(form), b => b.Visible && b.Text == "Save as memory");
                                    Assert.Contains(Descendants<MemoEdit>(form), m => m.Visible && m.AccessibleName == "Project question");
                                    Descendants<SimpleButton>(form).Single(b => b.Visible && b.Text == "Ask").PerformClick();
                                    Assert.Contains(Descendants<LabelControl>(form), label => label.Text == "Enter a question first.");
                                }
                                if (currentName == "Project Analyzer")
                                {
                                    var analyze = Descendants<SimpleButton>(form).Single(b => b.Visible && b.Text == "Analyze / Refresh");
                                    if (!refreshed)
                                    {
                                        refreshed = true;
                                        analyze.PerformClick();
                                        return;
                                    }
                                    var open = Descendants<SimpleButton>(form).Single(b => b.Visible && b.Text == "Open record");
                                    Assert.True(open.Enabled);
                                    var previewed = false;
                                    timer.Stop();
                                    form.BeginInvoke(new Action(() =>
                                    {
                                        var popup = System.Windows.Forms.Application.OpenForms.OfType<XtraForm>().FirstOrDefault(w => w != form);
                                        if (popup == null) return;
                                        previewed = Descendants<MemoEdit>(popup).Any(m => m.AccessibleName == "Analysis record" && m.Text.Length > 0);
                                        popup.Close();
                                    }));
                                    open.PerformClick();
                                    Assert.True(previewed);
                                    timer.Start();
                                    Assert.Contains(Descendants<GridControl>(form), g => g.AccessibleName == "Recommended actions");
                                    Assert.Contains(Descendants<ProgressBarControl>(form), b => b.Visible && b.AccessibleName == "Health score");
                                }
                                if (currentName == "Workspace")
                                {
                                    var handoff = Descendants<MemoEdit>(form).Single(m => m.AccessibleName == "Review session handoff");
                                    Assert.Contains("Implement JWT refresh token rotation", handoff.Text, StringComparison.Ordinal);
                                }
                                CaptureFull(form, $"page-{step + 1}-{currentName.ToLowerInvariant().Replace(" & ", "-").Replace(" ", "-")}");
                                step++;
                                if (step < pageNames.Length)
                                    tabs.SelectedTabPage = tabs.TabPages.Cast<XtraTabPage>().Single(p => p.Text == pageNames[step]);
                                else
                                {
                                    var toggle = Descendants<SimpleButton>(form).Single(b => b.AccessibleName == "Toggle light and dark theme");
                                    tabs.SelectedTabPage = tabs.TabPages.Cast<XtraTabPage>().Single(p => p.Text == "Dashboard");
                                    toggle.PerformClick();
                                }
                            }
                            else if (step == pageNames.Length)
                            {
                                Assert.Equal(ThemeMode.Light, UiTheme.Mode);
                                Assert.Equal("Light", File.ReadAllText(Path.Combine(services.DatabasePath + ".workspace", "theme")));
                                form.Size = new Size(1920, 1080);
                                form.PerformLayout();
                                CaptureFull(form, "page-10-dashboard-light");
                                var sidebarToggle = Descendants<SimpleButton>(form).Single(b => b.AccessibleName == "Toggle project explorer sidebar");
                                var topSidebarToggle = Descendants<SimpleButton>(form).Single(b => b.AccessibleName == "Show or hide projects sidebar");
                                sidebarToggle.PerformClick();
                                form.PerformLayout();
                                Assert.True(sidebarToggle.Visible);
                                Assert.Contains("Expand", sidebarToggle.ToolTip, StringComparison.OrdinalIgnoreCase);
                                Assert.NotNull(sidebarToggle.ImageOptions.Image);
                                Assert.True(sidebarToggle.Width >= 28 && sidebarToggle.Right <= sidebarToggle.Parent!.ClientSize.Width);
                                Assert.True(topSidebarToggle.Visible);
                                Assert.NotNull(topSidebarToggle.ImageOptions.Image);
                                CaptureFull(form, "page-12-sidebar-collapsed");
                                topSidebarToggle.PerformClick();
                                Assert.Contains("Collapse", sidebarToggle.ToolTip, StringComparison.OrdinalIgnoreCase);
                                var toggle = Descendants<SimpleButton>(form).Single(b => b.AccessibleName == "Toggle light and dark theme");
                                toggle.PerformClick();
                                step++;
                            }
                            else
                            {
                                timer.Stop();
                                form.Close();
                            }
                        }
                        catch (Exception ex) { failure = ex.ToString(); timer.Stop(); form.Close(); }
                    };
                    form.Shown += (_, _) => timer.Start();
                    System.Windows.Forms.Application.Run(form);
                    if (failure == null)
                    {
                        Assert.Equal(ThemeMode.Dark, UiTheme.Mode);
                        UiTheme.SetTheme(ThemeMode.Light);
                        using var reopened = new MainForm(services);
                        Assert.Equal(ThemeMode.Dark, UiTheme.Mode);
                        File.WriteAllText(Path.Combine(services.DatabasePath + ".workspace", "theme"), "Light");
                        using var light = new MainForm(services);
                        Assert.Equal(ThemeMode.Light, UiTheme.Mode);
                    }
                }
                catch (Exception ex) { failure = ex.ToString(); }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.IsBackground = true;
            thread.Start();
            Assert.True(thread.Join(TimeSpan.FromSeconds(30)));
            Assert.Null(failure);
        }
        finally { SqliteConnection.ClearAllPools(); root.Delete(true); }

        static void CaptureFull(Form form, string name)
        {
            var destination = Environment.GetEnvironmentVariable("PROJECTBRAIN_UI_CAPTURE");
            if (string.IsNullOrEmpty(destination)) return;
            Directory.CreateDirectory(destination);
            using var image = new Bitmap(form.Width, form.Height);
            form.DrawToBitmap(image, form.ClientRectangle with { Width = form.Width, Height = form.Height });
            image.Save(Path.Combine(destination, name + ".png"));
        }
    }

    [Fact]
    public async Task ProjectPdfReportExporter_AndIntelligenceDialog_RenderAndExportPdfCleanly()
    {
        var root = Directory.CreateTempSubdirectory("brain-pdf-intel-ui-");
        try
        {
            var dbPath = Path.Combine(root.FullName, "workspace.db");
            using var services = await DesktopServices.CreateAsync(dbPath);
            var project = await services.Projects.CreateAsync(
                "Debt Manager SaaS",
                "Local-first business finance & recurring obligations manager built with DevExpress and SQLite.");
            var folder = root.CreateSubdirectory("debt-manager");
            await File.WriteAllTextAsync(Path.Combine(folder.FullName, "README.md"),
                "# Debt Manager SaaS\nLocal-first business finance & recurring obligations manager.\n\n## Completed\n- [x] SQLite schema and EF Core migrations\n- [x] DevExpress WinForms UI shell\n\n## In Progress\n- [~] Local Ollama project analyzer integration\n\n## Next Steps\n- [ ] Implement JWT refresh token rotation\n- [ ] Add automated PDF handover report tests\n\n## Blocked\n- Blocked: Awaiting staging secret policy review\n\n## Decisions\n- Decision: Use SQLite with EF Core for zero-setup offline persistence\n");
            await File.WriteAllTextAsync(Path.Combine(folder.FullName, "package.json"),
                "{\"name\":\"debt-manager\",\"dependencies\":{\"next\":\"15.0.0\",\"react\":\"19.0.0\",\"@prisma/client\":\"6.0.0\"},\"scripts\":{\"dev\":\"next dev\"}}");

            var m1 = await services.Planning.CreateMilestoneAsync(project.Id, "M1 Core Persistence & Auth", "SQLite schema, migrations, and token rotation", DateTimeOffset.UtcNow.AddDays(10));
            _ = await services.Planning.CreateMilestoneAsync(project.Id, "M2 AI Intelligence & Reporting", "Local Ollama analysis and DevExpress PDF reports", DateTimeOffset.UtcNow.AddDays(21));
            var t1 = await services.Planning.CreateTaskAsync(project.Id, "JWT Refresh Token Rotation", "Implement rotating refresh tokens", ProjectBrain.Domain.Planning.TaskPriority.Critical, DateTimeOffset.UtcNow.AddDays(4), m1.Id);
            var t2 = await services.Planning.CreateTaskAsync(project.Id, "Local Ollama Analyzer", "Structured JSON task extraction", ProjectBrain.Domain.Planning.TaskPriority.High, DateTimeOffset.UtcNow.AddDays(6), m1.Id);
            await services.Planning.ChangeTaskStatusAsync(project.Id, t2.Id, t2.Revision, ProjectBrain.Domain.Planning.TaskStatus.InProgress, null);
            var t3 = await services.Planning.CreateTaskAsync(project.Id, "Staging Secret Policy", "Waiting for security sign-off", ProjectBrain.Domain.Planning.TaskPriority.Medium, null, m1.Id);
            await services.Planning.ChangeTaskStatusAsync(project.Id, t3.Id, t3.Revision, ProjectBrain.Domain.Planning.TaskStatus.Blocked, "Awaiting security review");
            var t4 = await services.Planning.CreateTaskAsync(project.Id, "DevExpress PDF Exporter", "Export project status to A4 PDF", ProjectBrain.Domain.Planning.TaskPriority.High, null, m1.Id);
            t4 = await services.Planning.ChangeTaskStatusAsync(project.Id, t4.Id, t4.Revision, ProjectBrain.Domain.Planning.TaskStatus.InProgress, null);
            t4 = await services.Planning.ChangeTaskStatusAsync(project.Id, t4.Id, t4.Revision, ProjectBrain.Domain.Planning.TaskStatus.Completed, null);
            await services.Planning.ChangeTaskStatusAsync(project.Id, t4.Id, t4.Revision, ProjectBrain.Domain.Planning.TaskStatus.Verified, null);

            var dec = await services.Knowledge.CreateDecisionAsync(project.Id, "Use SQLite with EF Core 10", "Desktop single-user offline app", "Zero-setup, transactional, WAL backups", "PostgreSQL", "Local backup required");
            await services.Knowledge.ChangeDecisionStatusAsync(project.Id, dec.Id, dec.Revision, ProjectBrain.Domain.Knowledge.DecisionStatus.Accepted);
            await services.Knowledge.CreateKnowledgeAsync(project.Id, "Architecture Summary", "Clean 4-layer architecture separating Domain, Application, Infrastructure, and DevExpress Desktop UI.");

            var dashboard = await services.Dashboard.GetAsync(project.Id);
            var milestones = await services.Planning.ListMilestonesAsync(project.Id, 100, 0);
            var tasks = await services.Planning.ListTasksAsync(project.Id, 200, 0);
            var decisions = await services.Knowledge.SearchDecisionsAsync(project.Id, null, 100, 0);
            var knowledge = await services.Knowledge.SearchKnowledgeAsync(project.Id, null, 100, 0);
            var scan = ProjectBrain.Application.Folders.ProjectFolderScanner.Scan(folder.FullName);

            var pdfPath = Path.Combine(root.FullName, "debt-manager-report.pdf");
            ProjectPdfReportExporter.Export(pdfPath, project, dashboard, milestones, tasks, decisions, knowledge, scan.SetupHint);

            Assert.True(File.Exists(pdfPath));
            var pdfBytes = await File.ReadAllBytesAsync(pdfPath);
            Assert.True(pdfBytes.Length > 4096, $"Expected a rich PDF report, got {pdfBytes.Length} bytes.");
            Assert.Equal("%PDF-", System.Text.Encoding.ASCII.GetString(pdfBytes, 0, 5));

            var captureDir = Environment.GetEnvironmentVariable("PROJECTBRAIN_UI_CAPTURE");
            if (!string.IsNullOrEmpty(captureDir))
            {
                Directory.CreateDirectory(captureDir);
                File.Copy(pdfPath, Path.Combine(captureDir, "sample-project-report.pdf"), overwrite: true);
                ProjectPdfReportExporter.ExportPreviewPng(
                    Path.Combine(captureDir, "sample-project-report-page1.png"),
                    project, dashboard, milestones, tasks, decisions, knowledge, scan.SetupHint);
            }

            var report = ProjectBrain.Infrastructure.AI.OllamaProjectAnalyst.BuildDeterministicReport(project.Name, scan, tasks);
            report = report with { TechStack = ["TypeScript", "Docker", "Prisma Migrations", "Prisma", "Automated Tests", "React"] };
            string? failure = null;
            var thread = new Thread(() =>
            {
                try
                {
                    using var dlg = new ProjectIntelligenceDialog(
                        project.Name,
                        project.Description,
                        dashboard.DevelopmentPhase,
                        report,
                        ["project-brain-analyst:latest", "qwen2.5-coder:1.5b"],
                        "project-brain-analyst:latest",
                        (_, _) => Task.FromResult(report));
                    dlg.StartPosition = FormStartPosition.Manual;
                    dlg.Location = new Point(-2400, -2400);
                    dlg.Shown += (_, _) =>
                    {
                        dlg.PerformLayout();
                        dlg.Refresh();
                        System.Windows.Forms.Application.DoEvents();
                        if (!string.IsNullOrEmpty(captureDir))
                        {
                            using var bmp = new Bitmap(dlg.Width, dlg.Height);
                            dlg.DrawToBitmap(bmp, new Rectangle(0, 0, dlg.Width, dlg.Height));
                            bmp.Save(Path.Combine(captureDir, "page-11-smart-intelligence-dialog.png"));
                        }
                        foreach (var size in new[] { dlg.Size, dlg.MinimumSize })
                        {
                            dlg.Size = size;
                            System.Windows.Forms.Application.DoEvents();
                            var grid = Descendants<GridControl>(dlg).First(g => g.Visible);
                            Assert.True(grid.Height >= 90, $"Review grid height: {grid.Height}");
                            var prompt = Descendants<SimpleButton>(dlg).Single(b => b.Text == "Generate code prompt");
                            Assert.True(prompt.Visible && prompt.Parent!.ClientRectangle.Contains(prompt.Bounds));
                            var badges = Descendants<FlowLayoutPanel>(dlg).First(flow => flow.Visible);
                            var lastBadge = badges.Controls.Cast<Control>().Max(b => b.Bottom + b.Margin.Bottom);
                            Assert.InRange(badges.Height - lastBadge, 0, 8);
                        }
                        dlg.Close();
                    };
                    System.Windows.Forms.Application.Run(dlg);
                }
                catch (Exception ex) { failure = ex.ToString(); }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.IsBackground = true;
            thread.Start();
            Assert.True(thread.Join(TimeSpan.FromSeconds(15)));
            Assert.Null(failure);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            root.Delete(true);
        }
    }

    private static IEnumerable<T> Descendants<T>(Control root) where T : Control
    {
        foreach (Control child in root.Controls)
        {
            if (child is T match) yield return match;
            foreach (var nested in Descendants<T>(child)) yield return nested;
        }
    }
}
