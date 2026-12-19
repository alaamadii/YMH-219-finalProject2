using DevExpress.XtraBars.Navigation;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraTab;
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
                    Assert.IsAssignableFrom<XtraForm>(form);
                    Assert.NotEmpty(Descendants<AccordionControl>(form));

                    using var timer = new System.Windows.Forms.Timer { Interval = 100 };
                    var stage = 0;
                    var ticks = 0;
                    timer.Tick += (_, _) =>
                    {
                        try
                        {
                            if (++ticks > 120) throw new TimeoutException($"Workspace test stopped at {stage}.");
                            var tabs = Descendants<XtraTabControl>(form).First();
                            var page = tabs.SelectedTabPage!;
                            var buttons = Descendants<SimpleButton>(page).Where(b => b.Visible).ToList();
                            if (stage == 0 && buttons.FirstOrDefault(b => b.Text == "Add to tasks") is { } add)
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
                                stage++;
                                library.SelectedTabPageIndex = 1;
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
                    if (navigation.Length != 9 || navigation.Any(button => button.ImageOptions.Image is null))
                        throw new InvalidOperationException("Every DevExpress navigation item should expose a vector icon.");
                    var tabs = Descendants<XtraTabControl>(form).Single(tab => tab.TabPages.Count == 9);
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
            _ = await services.Planning.CreateTaskAsync(first.Id, "Alpha only task");

            string? failure = null;
            var thread = new Thread(() =>
            {
                try
                {
                    using var form = new MainForm(services);
                    var selector = Descendants<ComboBoxEdit>(form).Single(combo => combo.AccessibleName == "Current project");
                    var tabs = Descendants<XtraTabControl>(form).Single(tab => tab.TabPages.Count == 9);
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
                            if (form.StatusText != "Ready") return;
                            if (++waitTicks < 2) return;
                            waitTicks = 0;

                            var tabs = Descendants<XtraTabControl>(form).Single(tab => tab.TabPages.Count == 9);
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
