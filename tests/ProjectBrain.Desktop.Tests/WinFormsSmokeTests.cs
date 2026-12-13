using Microsoft.Data.Sqlite;
using ProjectBrain.Desktop;
using ProjectBrain.Desktop.Ui;
using Xunit;

namespace ProjectBrain.Desktop.Tests;

public sealed class WinFormsSmokeTests
{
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
                    var tabs = form.Controls.OfType<TabControl>().Single();
                    using var timer = new System.Windows.Forms.Timer { Interval = 100 };
                    var ticks = 0;
                    timer.Tick += (_, _) =>
                    {
                        try
                        {
                            if (++ticks > 60) throw new TimeoutException("Import action did not appear.");
                            if (tabs.SelectedTab?.Controls.OfType<FlowLayoutPanel>().SingleOrDefault() is { } toolbar &&
                                toolbar.Controls.OfType<Button>().Any(button => button.Text == "Import project"))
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
                    form.Shown += (_, _) =>
                    {
                        tabs.SelectedTab = tabs.TabPages.Cast<TabPage>().Single(page => page.Text == "Onboarding");
                        timer.Start();
                    };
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
                    var selector = form.Controls.OfType<FlowLayoutPanel>().Single()
                        .Controls.OfType<ComboBox>().Single();
                    var tabs = form.Controls.OfType<TabControl>().Single();
                    var status = form.Controls.OfType<StatusStrip>().Single().Items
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
                                var grid = tabs.SelectedTab?.Controls.OfType<SplitContainer>().SingleOrDefault()?
                                    .Panel2.Controls.OfType<DataGridView>().SingleOrDefault();
                                var count = (grid?.DataSource as System.Collections.ICollection)?.Count;
                                throw new TimeoutException($"s={stage},alpha={form.SelectedProjectId == first.Id},busy={status.Text},loaded={tabs.SelectedTab?.Tag},data={count}");
                            }
                            if (stage == 0 && selector.Items.Count == 2 && selector.SelectedIndex >= 0 && status.Text == "Ready")
                            {
                                selector.SelectedIndex = 1;
                                tabs.SelectedTab = tabs.TabPages.Cast<TabPage>()
                                    .Single(page => page.Text == "Tasks & milestones");
                                stage = 1;
                            }
                            else if (stage == 1 && tabs.SelectedTab?.Controls.OfType<SplitContainer>().SingleOrDefault() is { } beta)
                            {
                                if (beta.Panel2.Controls.OfType<DataGridView>().Single().Rows.Count != 0)
                                    throw new InvalidOperationException("Another project's task appeared in Beta.");
                                selector.SelectedIndex = 0;
                                stage = 2;
                            }
                            else if (stage == 2 && tabs.SelectedTab?.Controls.OfType<SplitContainer>().SingleOrDefault() is { } alpha &&
                                     alpha.Panel2.Controls.OfType<DataGridView>().Single().Rows.Count == 1)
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
}
