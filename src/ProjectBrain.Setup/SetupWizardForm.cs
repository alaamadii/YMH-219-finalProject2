using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.Versioning;
using Microsoft.Win32;

namespace ProjectBrain.Setup;

[SupportedOSPlatform("windows")]
internal sealed class SetupWizardForm : Form
{
    private const string PayloadResourceName = "ProjectBrain.Setup.Payload.ProjectBrainLite.zip";
    private const string AppDisplayName = "Project Brain Lite";
    private const string AppVersion = "1.0.0";

    private static readonly Color BgCanvas = Color.FromArgb(18, 20, 26);
    private static readonly Color BgSidebar = Color.FromArgb(13, 15, 20);
    private static readonly Color BgSurface = Color.FromArgb(26, 29, 37);
    private static readonly Color AccentRed = Color.FromArgb(224, 49, 49);
    private static readonly Color SuccessGreen = Color.FromArgb(47, 158, 68);
    private static readonly Color TextPrimary = Color.FromArgb(241, 243, 245);
    private static readonly Color TextSecondary = Color.FromArgb(164, 173, 186);
    private static readonly Color BorderColor = Color.FromArgb(46, 51, 64);

    private readonly Label[] stepLabels = new Label[4];
    private readonly Panel contentHost;
    private readonly Button backButton;
    private readonly Button nextButton;
    private readonly Button cancelButton;

    // Step 1 controls
    private readonly Panel step1Panel;
    private readonly CheckBox acceptTermsCheck;

    // Step 2 controls
    private readonly Panel step2Panel;
    private readonly TextBox installPathBox;
    private readonly CheckBox desktopShortcutCheck;
    private readonly CheckBox startMenuShortcutCheck;

    // Step 3 controls
    private readonly Panel step3Panel;
    private readonly ProgressBar progressBar;
    private readonly Label progressStatusLabel;
    private readonly TextBox installLogBox;

    // Step 4 controls
    private readonly Panel step4Panel;
    private readonly Label completeSummaryLabel;
    private readonly CheckBox launchAfterCheck;

    private int currentStep;
    private bool isInstalling;
    private string installedExePath = string.Empty;

    public SetupWizardForm()
    {
        Text = "Project Brain Lite 1.0 — Kurulum Sihirbazı (Setup)";
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = true;
        Size = new Size(840, 540);
        BackColor = BgCanvas;
        ForeColor = TextPrimary;
        Font = new Font("Segoe UI", 9.5f);

        // Left sidebar
        var sidebar = new Panel
        {
            Dock = DockStyle.Left,
            Width = 242,
            BackColor = BgSidebar,
            Padding = new Padding(18, 24, 14, 20)
        };
        sidebar.Paint += (_, e) =>
        {
            using var pen = new Pen(BorderColor, 1f);
            e.Graphics.DrawLine(pen, sidebar.Width - 1, 0, sidebar.Width - 1, sidebar.Height);
            using var brush = new SolidBrush(AccentRed);
            e.Graphics.FillRectangle(brush, 0, 0, sidebar.Width, 4);
        };

        var brandTitle = new Label
        {
            Text = "PROJECT BRAIN\nLITE SETUP",
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI", 13.5f, FontStyle.Bold),
            AutoSize = true,
            Location = new Point(20, 24)
        };
        var brandSub = new Label
        {
            Text = "Sürüm 1.0 · DevExpress & SQLite\nYMH219 NTP Proje Teslimi",
            UseMnemonic = false,
            ForeColor = TextSecondary,
            Font = new Font("Segoe UI", 7.8f),
            AutoSize = true,
            Location = new Point(18, 82)
        };
        sidebar.Controls.Add(brandTitle);
        sidebar.Controls.Add(brandSub);

        string[] stepTitles =
        [
            "1. Hoş Geldiniz",
            "2. Kurulum Konumu",
            "3. Yükleme İşlemi",
            "4. Kurulum Tamamlandı"
        ];
        for (var i = 0; i < 4; i++)
        {
            stepLabels[i] = new Label
            {
                Text = stepTitles[i],
                Location = new Point(18, 148 + i * 42),
                Size = new Size(214, 30),
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Segoe UI", 9.0f, FontStyle.Regular),
                ForeColor = TextSecondary
            };
            sidebar.Controls.Add(stepLabels[i]);
        }

        // Bottom footer
        var footer = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 62,
            BackColor = BgSidebar,
            Padding = new Padding(20, 12, 20, 12)
        };
        footer.Paint += (_, e) =>
        {
            using var pen = new Pen(BorderColor, 1f);
            e.Graphics.DrawLine(pen, 0, 0, footer.Width, 0);
        };

        cancelButton = CreateButton("İptal", false, new Point(496, 14), 92);
        cancelButton.Click += (_, _) =>
        {
            if (!isInstalling) Close();
        };

        backButton = CreateButton("< Geri", false, new Point(598, 14), 98);
        backButton.Click += (_, _) => ShowStep(currentStep - 1);

        nextButton = CreateButton("İleri >", true, new Point(706, 14), 112);
        nextButton.Click += async (_, _) => await HandleNextAsync();

        footer.Controls.Add(cancelButton);
        footer.Controls.Add(backButton);
        footer.Controls.Add(nextButton);

        // Main content area
        contentHost = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = BgCanvas,
            Padding = new Padding(28, 24, 28, 20)
        };

        // --- STEP 1: Welcome ---
        step1Panel = CreateStepPanel();
        step1Panel.Controls.Add(CreateHeading("Project Brain Lite Kurulumuna Hoş Geldiniz", 0));
        step1Panel.Controls.Add(CreateBody(
            "Bu sihirbaz, DevExpress WinForms 26.1.7 tabanlı Project Brain Lite masaüstü uygulamasını bilgisayarınıza kuracaktır.\n\n" +
            "Uygulama Özellikleri:\n" +
            "• Yerel SQLite veritabanı ile çevrim dışı proje, görev, kilometre taşı ve karar yönetimi\n" +
            "• Git, kaynak kod ve Markdown taraması ile Akıllı Proje Analizi (Yerel Ollama desteği)\n" +
            "• DevExpress PDF Raporu ve doğrulanmış JSON oryantasyon paketi dışa aktarımı\n\n" +
            "Sistem Gereksinimleri:\n" +
            "• Windows 10 / 11 (64-bit) ve .NET 10 Desktop Runtime\n" +
            "• Yaklaşık 95 MB boş disk alanı (Veritabanı %LOCALAPPDATA%\\ProjectBrainLite altında tutulur)",
            46, 260));

        acceptTermsCheck = new CheckBox
        {
            Text = "Kurulum ve yerel veri saklama koşullarını kabul ediyorum.",
            UseMnemonic = false,
            Location = new Point(0, 326),
            Size = new Size(540, 28),
            Checked = true,
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI", 9.2f, FontStyle.Bold)
        };
        acceptTermsCheck.CheckedChanged += (_, _) => UpdateNavigationButtons();
        step1Panel.Controls.Add(acceptTermsCheck);

        // --- STEP 2: Install Directory & Shortcuts ---
        step2Panel = CreateStepPanel();
        step2Panel.Controls.Add(CreateHeading("Kurulum Dizinini ve Kısayolları Seçin", 0));
        step2Panel.Controls.Add(CreateBody(
            "Project Brain Lite aşağıdaki klasöre kurulacaktır. Farklı bir konum seçmek için 'Gözat...' butonunu kullanabilirsiniz.",
            46, 52));

        var pathLabel = new Label
        {
            Text = "Hedef Kurulum Klasörü:",
            Location = new Point(0, 108),
            AutoSize = true,
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI", 9.2f, FontStyle.Bold)
        };
        step2Panel.Controls.Add(pathLabel);

        var defaultDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Programs",
            "ProjectBrainLite");
        installPathBox = new TextBox
        {
            Text = defaultDir,
            Location = new Point(0, 134),
            Size = new Size(375, 28),
            BackColor = BgSurface,
            ForeColor = TextPrimary,
            BorderStyle = BorderStyle.FixedSingle,
            Font = new Font("Segoe UI", 9.5f)
        };
        step2Panel.Controls.Add(installPathBox);

        var browseBtn = CreateButton("Gözat...", false, new Point(384, 131), 90);
        browseBtn.Click += (_, _) =>
        {
            using var dlg = new FolderBrowserDialog
            {
                Description = "Project Brain Lite kurulum klasörünü seçin",
                SelectedPath = installPathBox.Text
            };
            if (dlg.ShowDialog(this) == DialogResult.OK)
                installPathBox.Text = Path.Combine(dlg.SelectedPath, "ProjectBrainLite");
        };
        step2Panel.Controls.Add(browseBtn);

        var shortcutsBox = new GroupBox
        {
            Text = " Kısayol Seçenekleri ",
            Location = new Point(0, 184),
            Size = new Size(474, 106),
            ForeColor = TextSecondary,
            Font = new Font("Segoe UI", 9f, FontStyle.Bold)
        };
        desktopShortcutCheck = new CheckBox
        {
            Text = "Masaüstünde 'Project Brain Lite' kısayolu oluştur",
            Location = new Point(16, 30),
            Size = new Size(430, 26),
            Checked = true,
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI", 9.2f)
        };
        startMenuShortcutCheck = new CheckBox
        {
            Text = "Windows Başlat Menüsüne program kısayolu ekle",
            Location = new Point(16, 62),
            Size = new Size(430, 26),
            Checked = true,
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI", 9.2f)
        };
        shortcutsBox.Controls.Add(desktopShortcutCheck);
        shortcutsBox.Controls.Add(startMenuShortcutCheck);
        step2Panel.Controls.Add(shortcutsBox);

        step2Panel.Controls.Add(CreateBody(
            "Gerekli disk alanı: ~95 MB  ·  Kaldırma kaydı: Windows Program Ekle/Kaldır destekli",
            310, 28));

        // --- STEP 3: Installing ---
        step3Panel = CreateStepPanel();
        step3Panel.Controls.Add(CreateHeading("Project Brain Lite Kuruluyor...", 0));
        progressStatusLabel = new Label
        {
            Text = "Kurulum dosyaları hazırlanıyor...",
            Location = new Point(0, 48),
            Size = new Size(475, 24),
            ForeColor = TextSecondary
        };
        step3Panel.Controls.Add(progressStatusLabel);

        progressBar = new ProgressBar
        {
            Location = new Point(0, 78),
            Size = new Size(474, 24),
            Style = ProgressBarStyle.Continuous,
            Minimum = 0,
            Maximum = 100
        };
        step3Panel.Controls.Add(progressBar);

        installLogBox = new TextBox
        {
            Location = new Point(0, 118),
            Size = new Size(474, 224),
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            BackColor = BgSurface,
            ForeColor = Color.FromArgb(198, 212, 230),
            BorderStyle = BorderStyle.FixedSingle,
            Font = new Font("Consolas", 8.5f)
        };
        step3Panel.Controls.Add(installLogBox);

        // --- STEP 4: Complete ---
        step4Panel = CreateStepPanel();
        step4Panel.Controls.Add(CreateHeading("Kurulum Başarıyla Tamamlandı!", 0));
        completeSummaryLabel = CreateBody(
            "Project Brain Lite bilgisayarınıza başarıyla kuruldu.\n\n" +
            "Uygulamayı Başlat Menüsünden, Masaüstü kısayolundan veya aşağıdaki seçeneği işaretleyerek hemen başlatabilirsiniz.",
            48, 130);
        step4Panel.Controls.Add(completeSummaryLabel);

        var badgePanel = new Panel
        {
            Location = new Point(0, 194),
            Size = new Size(474, 62),
            BackColor = BgSurface
        };
        badgePanel.Paint += (_, e) =>
        {
            using var pen = new Pen(SuccessGreen, 1.5f);
            e.Graphics.DrawRectangle(pen, 0, 0, badgePanel.Width - 1, badgePanel.Height - 1);
            using var bar = new SolidBrush(SuccessGreen);
            e.Graphics.FillRectangle(bar, 0, 0, 5, badgePanel.Height);
        };
        badgePanel.Controls.Add(new Label
        {
            Text = "✓  DevExpress WinForms 26.1.7, SQLite 10 ve Akıllı Proje Analizi hazır.\n" +
                   "    Veritabanı ilk açılışta %LOCALAPPDATA%\\ProjectBrainLite altında oluşturulur.",
            Location = new Point(16, 12),
            Size = new Size(446, 40),
            ForeColor = Color.FromArgb(182, 242, 194),
            Font = new Font("Segoe UI", 8.8f)
        });
        step4Panel.Controls.Add(badgePanel);

        launchAfterCheck = new CheckBox
        {
            Text = "Project Brain Lite uygulamasını şimdi başlat",
            Location = new Point(0, 286),
            Size = new Size(420, 28),
            Checked = true,
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
        };
        step4Panel.Controls.Add(launchAfterCheck);

        contentHost.Controls.Add(step1Panel);
        contentHost.Controls.Add(step2Panel);
        contentHost.Controls.Add(step3Panel);
        contentHost.Controls.Add(step4Panel);

        Controls.Add(contentHost);
        Controls.Add(sidebar);
        Controls.Add(footer);

        ShowStep(0);
    }

    public static void CaptureAllSteps(string outputDirectory)
    {
        Directory.CreateDirectory(outputDirectory);
        using var form = new SetupWizardForm();
        form.StartPosition = FormStartPosition.Manual;
        form.Location = new Point(-2400, -2400);
        form.Show();

        void Save(string fileName)
        {
            form.PerformLayout();
            form.Refresh();
            Application.DoEvents();
            using var bmp = new Bitmap(form.Width, form.Height);
            form.DrawToBitmap(bmp, new Rectangle(0, 0, form.Width, form.Height));
            bmp.Save(Path.Combine(outputDirectory, fileName), System.Drawing.Imaging.ImageFormat.Png);
        }

        form.ShowStep(0);
        Save("setup_step1_welcome.png");

        form.ShowStep(1);
        Save("setup_step2_directory.png");

        form.ShowStep(2);
        form.progressBar.Value = 78;
        form.progressStatusLabel.Text = "Dosyalar çıkarılıyor (142 / 182): DevExpress.XtraGrid.v26.1.dll";
        form.installLogBox.Text = string.Join(Environment.NewLine,
        [
            "[INFO] Kurulum dizini oluşturuldu: %LOCALAPPDATA%\\Programs\\ProjectBrainLite",
            "[OK] ProjectBrain.Desktop.exe çıkarıldı.",
            "[OK] ProjectBrain.Domain.dll, Application.dll, Infrastructure.dll çıkarıldı.",
            "[OK] DevExpress WinForms 26.1.7 kütüphaneleri çıkarıldı.",
            "[OK] e_sqlite3.dll (SQLite native runtime) çıkarıldı.",
            "[INFO] Masaüstü ve Başlat Menüsü kısayolları hazırlanıyor..."
        ]);
        Save("setup_step3_installing.png");

        form.ShowStep(3);
        form.completeSummaryLabel.Text =
            "Project Brain Lite bilgisayarınıza başarıyla kuruldu.\n\n" +
            $"Kurulum Konumu:\n{form.installPathBox.Text}\n\n" +
            "Masaüstü ve Başlat Menüsü kısayolları ile Windows Program Ekle/Kaldır kaydı oluşturuldu.";
        Save("setup_step4_complete.png");

        form.Close();
    }

    private static Panel CreateStepPanel() => new()
    {
        Dock = DockStyle.Fill,
        BackColor = BgCanvas,
        Visible = false
    };

    private static Label CreateHeading(string text, int y) => new()
    {
        Text = text,
        UseMnemonic = false,
        Location = new Point(0, y),
        Size = new Size(550, 34),
        ForeColor = TextPrimary,
        Font = new Font("Segoe UI", 12.2f, FontStyle.Bold)
    };

    private static Label CreateBody(string text, int y, int height) => new()
    {
        Text = text,
        UseMnemonic = false,
        Location = new Point(0, y),
        Size = new Size(550, height),
        ForeColor = TextSecondary,
        Font = new Font("Segoe UI", 9.3f)
    };

    private static Button CreateButton(string text, bool primary, Point location, int width)
    {
        var btn = new Button
        {
            Text = text,
            Location = location,
            Size = new Size(width, 34),
            FlatStyle = FlatStyle.Flat,
            BackColor = primary ? AccentRed : BgSurface,
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI", 9.2f, primary ? FontStyle.Bold : FontStyle.Regular),
            Cursor = Cursors.Hand
        };
        btn.FlatAppearance.BorderColor = primary ? AccentRed : BorderColor;
        btn.FlatAppearance.BorderSize = 1;
        return btn;
    }

    private void ShowStep(int step)
    {
        currentStep = Math.Clamp(step, 0, 3);
        step1Panel.Visible = currentStep == 0;
        step2Panel.Visible = currentStep == 1;
        step3Panel.Visible = currentStep == 2;
        step4Panel.Visible = currentStep == 3;

        for (var i = 0; i < 4; i++)
        {
            if (i == currentStep)
            {
                stepLabels[i].ForeColor = TextPrimary;
                stepLabels[i].Font = new Font("Segoe UI", 9.0f, FontStyle.Bold);
            }
            else if (i < currentStep)
            {
                stepLabels[i].ForeColor = SuccessGreen;
                stepLabels[i].Font = new Font("Segoe UI", 8.8f, FontStyle.Regular);
            }
            else
            {
                stepLabels[i].ForeColor = TextSecondary;
                stepLabels[i].Font = new Font("Segoe UI", 8.8f, FontStyle.Regular);
            }
        }

        UpdateNavigationButtons();
    }

    private void UpdateNavigationButtons()
    {
        backButton.Enabled = !isInstalling && currentStep == 1;
        cancelButton.Enabled = !isInstalling && currentStep < 3;
        cancelButton.Visible = currentStep < 3;

        if (currentStep == 0)
        {
            nextButton.Text = "İleri >";
            nextButton.Enabled = acceptTermsCheck.Checked;
        }
        else if (currentStep == 1)
        {
            nextButton.Text = "Kur";
            nextButton.Enabled = !string.IsNullOrWhiteSpace(installPathBox.Text);
        }
        else if (currentStep == 2)
        {
            nextButton.Text = "Kuruluyor...";
            nextButton.Enabled = false;
        }
        else
        {
            nextButton.Text = "Bitir";
            nextButton.Enabled = true;
        }
    }

    private async Task HandleNextAsync()
    {
        if (currentStep == 0)
        {
            ShowStep(1);
        }
        else if (currentStep == 1)
        {
            ShowStep(2);
            await RunInstallationAsync();
        }
        else if (currentStep == 3)
        {
            if (launchAfterCheck.Checked && File.Exists(installedExePath))
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = installedExePath,
                    WorkingDirectory = Path.GetDirectoryName(installedExePath) ?? string.Empty,
                    UseShellExecute = true
                });
            }
            Close();
        }
    }

    private async Task RunInstallationAsync()
    {
        isInstalling = true;
        UpdateNavigationButtons();
        installLogBox.Clear();
        progressBar.Value = 0;

        var targetDir = installPathBox.Text.Trim();
        var createDesktop = desktopShortcutCheck.Checked;
        var createStartMenu = startMenuShortcutCheck.Checked;

        void Log(string message)
        {
            if (InvokeRequired)
            {
                Invoke(() => Log(message));
                return;
            }
            installLogBox.AppendText(message + Environment.NewLine);
        }

        void ReportProgress(int pct, string status)
        {
            if (InvokeRequired)
            {
                Invoke(() => ReportProgress(pct, status));
                return;
            }
            progressBar.Value = Math.Clamp(pct, 0, 100);
            progressStatusLabel.Text = status;
        }

        try
        {
            await Task.Run(() =>
            {
                ReportProgress(5, "Kurulum dizini hazırlanıyor...");
                Directory.CreateDirectory(targetDir);
                Log($"[INFO] Kurulum klasörü oluşturuldu: {targetDir}");

                using var payloadStream = OpenPayloadStream();
                using var archive = new ZipArchive(payloadStream, ZipArchiveMode.Read);
                var entries = archive.Entries.Where(e => !string.IsNullOrEmpty(e.Name)).ToList();
                var total = Math.Max(1, entries.Count);

                for (var i = 0; i < entries.Count; i++)
                {
                    var entry = entries[i];
                    var destPath = Path.GetFullPath(Path.Combine(targetDir, entry.FullName));
                    if (!destPath.StartsWith(Path.GetFullPath(targetDir), StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("Geçersiz arşiv dosya yolu tespit edildi.");

                    Directory.CreateDirectory(Path.GetDirectoryName(destPath)!);
                    entry.ExtractToFile(destPath, overwrite: true);

                    var pct = 10 + (int)(75.0 * (i + 1) / total);
                    if (i % 6 == 0 || i == entries.Count - 1)
                    {
                        ReportProgress(pct, $"Dosyalar çıkarılıyor ({i + 1} / {total}): {entry.Name}");
                    }
                }
                Log($"[OK] {entries.Count} uygulama dosyası çıkarıldı.");

                installedExePath = Path.Combine(targetDir, "ProjectBrain.Desktop.exe");
                if (!File.Exists(installedExePath))
                    throw new FileNotFoundException("ProjectBrain.Desktop.exe pakette bulunamadı.", installedExePath);

                ReportProgress(88, "Windows kısayolları oluşturuluyor...");
                if (createDesktop)
                {
                    var desktopLnk = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                        "Project Brain Lite.lnk");
                    CreateWindowsShortcut(desktopLnk, installedExePath, targetDir);
                    Log($"[OK] Masaüstü kısayolu oluşturuldu: {desktopLnk}");
                }

                if (createStartMenu)
                {
                    var startDir = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.StartMenu),
                        "Programs",
                        "Project Brain Lite");
                    Directory.CreateDirectory(startDir);
                    var startLnk = Path.Combine(startDir, "Project Brain Lite.lnk");
                    CreateWindowsShortcut(startLnk, installedExePath, targetDir);
                    Log($"[OK] Başlat Menüsü kısayolu oluşturuldu: {startLnk}");
                }

                ReportProgress(95, "Kayıt defteri (Program Ekle/Kaldır) güncelleniyor...");
                RegisterUninstallEntry(targetDir, installedExePath);
                Log("[OK] Windows Program Ekle/Kaldır kaydı oluşturuldu.");

                ReportProgress(100, "Kurulum tamamlandı.");
            });

            completeSummaryLabel.Text =
                "Project Brain Lite bilgisayarınıza başarıyla kuruldu.\n\n" +
                $"Kurulum Konumu:\n{targetDir}\n\n" +
                "Masaüstü ve Başlat Menüsü kısayolları ile Windows Program Ekle/Kaldır kaydı oluşturuldu.";
            isInstalling = false;
            ShowStep(3);
        }
        catch (Exception ex)
        {
            isInstalling = false;
            Log($"[HATA] {ex.Message}");
            MessageBox.Show(this, $"Kurulum sırasında bir hata oluştu:\n{ex.Message}", "Kurulum Hatası", MessageBoxButtons.OK, MessageBoxIcon.Error);
            ShowStep(1);
        }
    }

    private static Stream OpenPayloadStream()
    {
        var embedded = Assembly.GetExecutingAssembly().GetManifestResourceStream(PayloadResourceName);
        if (embedded is not null) return embedded;

        var externalZip = Path.Combine(AppContext.BaseDirectory, "Payload", "ProjectBrainLite.zip");
        if (File.Exists(externalZip)) return File.OpenRead(externalZip);

        throw new FileNotFoundException(
            "Gömülü kurulum paketi (ProjectBrainLite.zip) bulunamadı. Lütfen installer/build-setup.ps1 ile derleyin.");
    }

    private static void CreateWindowsShortcut(string shortcutPath, string targetExe, string workingDir)
    {
        var escapedLnk = shortcutPath.Replace("'", "''", StringComparison.Ordinal);
        var escapedExe = targetExe.Replace("'", "''", StringComparison.Ordinal);
        var escapedDir = workingDir.Replace("'", "''", StringComparison.Ordinal);
        var ps = $"$s=(New-Object -ComObject WScript.Shell).CreateShortcut('{escapedLnk}');" +
                 $"$s.TargetPath='{escapedExe}';" +
                 $"$s.WorkingDirectory='{escapedDir}';" +
                 $"$s.Description='Project Brain Lite — Software Project Knowledge & AI Assistant';" +
                 $"$s.Save()";
        using var proc = Process.Start(new ProcessStartInfo
        {
            FileName = "powershell.exe",
            Arguments = $"-NoProfile -NonInteractive -WindowStyle Hidden -Command \"{ps}\"",
            CreateNoWindow = true,
            UseShellExecute = false
        });
        proc?.WaitForExit(8000);
    }

    private static void RegisterUninstallEntry(string installDir, string exePath)
    {
        using var key = Registry.CurrentUser.CreateSubKey(
            @"Software\Microsoft\Windows\CurrentVersion\Uninstall\ProjectBrainLite");
        if (key is null) return;
        key.SetValue("DisplayName", AppDisplayName);
        key.SetValue("DisplayVersion", AppVersion);
        key.SetValue("Publisher", "Alaa K M Madi — Firat University YMH219");
        key.SetValue("InstallLocation", installDir);
        key.SetValue("DisplayIcon", exePath);
        key.SetValue("NoModify", 1, RegistryValueKind.DWord);
        key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
        var escapedDir = installDir.Replace("\"", string.Empty, StringComparison.Ordinal);
        key.SetValue("UninstallString", $"powershell.exe -NoProfile -Command \"Remove-Item -LiteralPath '{escapedDir}' -Recurse -Force\"");
    }
}
