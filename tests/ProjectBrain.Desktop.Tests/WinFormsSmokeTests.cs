using Microsoft.Data.Sqlite;
using ProjectBrain.Desktop;
using ProjectBrain.Desktop.Ui;
using Xunit;

namespace ProjectBrain.Desktop.Tests;

public sealed class WinFormsSmokeTests
{
    private static readonly string[] GalleryPageNames =
    [
        "Workspace",
        "Dashboard",
        "Projects",
        "Tasks & milestones",
        "Knowledge & decisions",
        "Evidence & timeline",
        "Prompt generator",
        "Onboarding",
        "Backup & settings"
    ];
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
                    using var timer = new System.Windows.Forms.Timer { Interval = 100 };
                    var stage = 0;
                    var ticks = 0;
                    timer.Tick += (_, _) =>
                    {
                        try
                        {
                            if (++ticks > 100) throw new TimeoutException($"Workspace test stopped at {stage}.");
                            var tabs = Descendants<TabControl>(form).First();
                            var page = tabs.SelectedTab!;
                            var buttons = Descendants<Button>(page).Where(b => b.Visible).ToList();
                            if (stage == 0 && buttons.FirstOrDefault(b => b.Text == "Add to tasks") is { } add)
                            {
                                stage++;
                                add.PerformClick();
                            }
                            else if (stage == 1 && buttons.FirstOrDefault(b => b.Text == "Draft Codex prompt") is { } draft)
                            {
                                Assert.Equal("Workspace", page.Text);
                                Assert.Contains(Descendants<RichTextBox>(page), box => box.Text.Contains("Use integer counts", StringComparison.Ordinal));
                                Capture(form, "workspace-wide");
                                form.Size = new Size(1000, 700);
                                Capture(form, "workspace-compact");
                                stage++;
                                draft.PerformClick();
                            }
                            else if (stage == 2 && Descendants<RichTextBox>(page).Any(box => box.Text.Contains("README.md:2", StringComparison.Ordinal)))
                            {
                                Assert.Contains(Descendants<RichTextBox>(page), box => box.Text.Contains("Task: Test inventory counts", StringComparison.Ordinal));
                                Capture(form, "prompt-compact");
                                stage++;
                                tabs.SelectedTab = tabs.TabPages.Cast<TabPage>().Single(p => p.Text == "Knowledge & decisions");
                            }
                            else if (stage == 3 && Descendants<TabControl>(page).FirstOrDefault(t => t.TabPages.Count == 3) is { } library)
                            {
                                stage++;
                                library.SelectedIndex = 1;
                            }
                            else if (stage == 4 && Descendants<RichTextBox>(page).Any(box => box.Text.Contains("Developer: test empty inventory", StringComparison.Ordinal)))
                            {
                                stage++;
                                tabs.SelectedTab = tabs.TabPages.Cast<TabPage>().Single(p => p.Text == "Dashboard");
                            }
                            else if (stage == 5 && buttons.Any(b => b.Text == "Refresh dashboard"))
                            {
                                Assert.Contains(Descendants<Label>(page), label => label.Text.Contains("README.md:2", StringComparison.Ordinal));
                                Assert.Contains(Descendants<Label>(page), label => label.Text.Contains("Test inventory counts", StringComparison.Ordinal));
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
            Assert.True(thread.Join(TimeSpan.FromSeconds(15)));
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
                    var navigation = Descendants<Button>(form)
                        .Where(button => button.AccessibleName?.StartsWith("Open ", StringComparison.Ordinal) == true)
                        .ToArray();
                    if (navigation.Length != 9 || navigation.Any(button => button.Image is null))
                        throw new InvalidOperationException("Every navigation item should expose a Fluent icon.");
                    var tabs = Descendants<TabControl>(form).Single(tab => tab.TabPages.Count == 9);
                    using var timer = new System.Windows.Forms.Timer { Interval = 100 };
                    var ticks = 0;
                    timer.Tick += (_, _) =>
                    {
                        try
                        {
                            if (++ticks > 60) throw new TimeoutException("Import action did not appear.");
                            if (tabs.SelectedTab is { Text: "Workspace" } landing &&
                                Descendants<Button>(landing).Any(b => b.Visible && b.Text == "Open project folder"))
                            {
                                tabs.SelectedTab = tabs.TabPages.Cast<TabPage>().Single(p => p.Text == "Onboarding");
                            }
                            if (tabs.SelectedTab is { } page &&
                                Descendants<Button>(page).Any(button => button.Text.Contains("Choose JSON file", StringComparison.OrdinalIgnoreCase)))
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
            Assert.True(thread.Join(TimeSpan.FromSeconds(12)), "Desktop form did not close within 12 seconds.");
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
            _ = await services.Planning.CreateTaskAsync(first.Id, "Alpha only task");

            string? failure = null;
            var thread = new Thread(() =>
            {
                try
                {
                    using var form = new MainForm(services);
                    var selector = Descendants<ComboBox>(form).Single(combo => combo.AccessibleName == "Current project");
                    var tabs = Descendants<TabControl>(form).Single(tab => tab.TabPages.Count == 9);
                    var status = Descendants<StatusStrip>(form).Single().Items
                        .OfType<ToolStripStatusLabel>().Single();
                    var stage = 0;
                    var ticks = 0;
                    using var timer = new System.Windows.Forms.Timer { Interval = 100 };
                    timer.Tick += (_, _) =>
                    {
                        try
                        {
                            if (++ticks > 100)
                            {
                                var count = tabs.SelectedTab is { } page ? Descendants<Button>(page).Count(button => button.Tag is Guid) : 0;
                                throw new TimeoutException($"s={stage},alpha={form.SelectedProjectId == first.Id},busy={status.Text},loaded={tabs.SelectedTab?.Tag},data={count}");
                            }
                            if (stage == 0 && selector.Items.Count == 2 && selector.SelectedIndex >= 0 && status.Text == "Ready")
                            {
                                selector.SelectedIndex = 1;
                                tabs.SelectedTab = tabs.TabPages.Cast<TabPage>()
                                    .Single(page => page.Text == "Tasks & milestones");
                                stage = 1;
                            }
                            else if (stage == 1 && tabs.SelectedTab is { } beta &&
                                     Descendants<Button>(beta).All(button => button.Tag is not Guid))
                            {
                                selector.SelectedIndex = 0;
                                stage = 2;
                            }
                            else if (stage == 2 && tabs.SelectedTab is { } alpha &&
                                     Descendants<Button>(alpha).Count(button => button.Tag is Guid) == 1)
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
                    var pageNames = GalleryPageNames;
                    var step = 0;
                    var waitTicks = 0;
                    var ticks = 0;
                    using var timer = new System.Windows.Forms.Timer { Interval = 120 };
                    timer.Tick += (_, _) =>
                    {
                        try
                        {
                            if (++ticks > 160) throw new TimeoutException($"Gallery traversal timed out at step {step}.");
                            var status = Descendants<StatusStrip>(form).Single().Items.OfType<ToolStripStatusLabel>().Single();
                            if (status.Text != "Ready") return;
                            if (++waitTicks < 2) return;
                            waitTicks = 0;

                            var tabs = Descendants<TabControl>(form).Single(tab => tab.TabPages.Count == 9);
                            var selector = Descendants<ComboBox>(form).Single(c => c.AccessibleName == "Current project");
                            if (selector.SelectedItem?.ToString() != "Debt Manager SaaS")
                            {
                                var idx = selector.Items.Cast<object>().ToList().FindIndex(i => i.ToString() == "Debt Manager SaaS");
                                if (idx >= 0) { selector.SelectedIndex = idx; return; }
                            }
                            if (step < pageNames.Length)
                            {
                                var currentName = pageNames[step];
                                if (tabs.SelectedTab?.Text != currentName)
                                {
                                    tabs.SelectedTab = tabs.TabPages.Cast<TabPage>().Single(p => p.Text == currentName);
                                    return;
                                }
                                CaptureFull(form, $"page-{step + 1}-{currentName.ToLowerInvariant().Replace(" & ", "-").Replace(" ", "-")}");
                                step++;
                                if (step < pageNames.Length)
                                    tabs.SelectedTab = tabs.TabPages.Cast<TabPage>().Single(p => p.Text == pageNames[step]);
                                else
                                {
                                    var toggle = Descendants<Button>(form).Single(b => b.AccessibleName == "Toggle light and dark theme");
                                    tabs.SelectedTab = tabs.TabPages.Cast<TabPage>().Single(p => p.Text == "Dashboard");
                                    toggle.PerformClick();
                                }
                            }
                            else if (step == pageNames.Length)
                            {
                                CaptureFull(form, "page-10-dashboard-light");
                                // Toggle back to dark so subsequent tests keep default theme
                                var toggle = Descendants<Button>(form).Single(b => b.AccessibleName == "Toggle light and dark theme");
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
                }
                catch (Exception ex) { failure = ex.ToString(); }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.IsBackground = true;
            thread.Start();
            Assert.True(thread.Join(TimeSpan.FromSeconds(25)));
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

    private static IEnumerable<T> Descendants<T>(Control root) where T : Control
    {
        foreach (Control child in root.Controls)
        {
            if (child is T match) yield return match;
            foreach (var nested in Descendants<T>(child)) yield return nested;
        }
    }
}
