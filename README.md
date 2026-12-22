# ProjectBrain Lite – Yapay Zekâ Destekli Proje, Görev ve Bilgi Yönetim Sistemi

ProjectBrain Lite, Windows üzerinde bir yazılım projesinin görevlerini, kararlarını ve açık sorunlarını aynı yerde izlemeyi sağlar. Bir sonraki çalışma oturumuna başlarken **Analyzer** ile engelleri inceleyebilir, **Memory Center** üzerinden karar gerekçesini okuyabilir ve **Prompt Generator** ile seçili göreve ait bir devir metni oluşturabilirsiniz.

## YMH219 proje raporu ve teslim dosyaları

**[Teslim raporunu aç (PDF, 21 sayfa)](docs/NTP-Rapor%20Dosyas%C4%B1.pdf)**

Depo kökünden dosya yolu `docs/NTP-Rapor Dosyası.pdf`.

- [Word belgesi](docs/NTP-Rapor%20Dosyas%C4%B1.docx) · `docs/NTP-Rapor Dosyası.docx`
- [Rapor metni ve görseller](docs/university-report-tr.md)
- [Sunum](docs/university-presentation-tr.md) · [Canlı demo](docs/university-demo-script-tr.md)
- [Belgeler](docs/README.md) · [Teknik doğrulama](PROJECT.md)

## Uygulama görünümü

![Kampüs Kütüphanesi örneğinde genel görünüm](docs/report-assets/dashboard.png)

## İlk proje

1. **Projects** bölümünde **Create project** ile başlayın. Sihirbazda yalnızca proje adı zorunludur. Özet adımında bilgileri kontrol edip kaydedin.
2. **Workspace → Project Details** altında kayıtları inceleyin. **Ctrl+L** ile etkin projeyi değiştirin. Klasör bağlantısı, tarama ve Git bilgisi isteğe bağlıdır.
3. **Milestones** altında bir teslim hedefi, **Tasks** altında görevler oluşturun. Öncelik, tarih, tahmini süre, alt görev ve ön koşul ekleyin. **Kanban** kartlarını taşırken durum kuralları geçerlidir. Tamamlanma ve doğrulama ayrı adımlardır.
4. **Memory Center** altında bir sorun kaydedin. Görevi, ilgili çözümü veya kararı ilişkilendirin. Önemli girdileri sabitleyin. **Timeline** üzerinden değişiklikleri izleyin.
5. **Dashboard** ile ilerlemeyi ve yaklaşan tarihleri, **Analyzer** ile riskleri ve önerilerin gerekçelerini inceleyin. **F5** görünümü yeniler. **Ctrl+B** gezinme çubuğunu açıp kapatır.
6. **Reports → Export PDF report** ile rapor alın. JSON ile proje aktarımı ve **Settings** içindeki SQLite yedeği farklı amaçlara hizmet eder.

## Windows kurulumu

Hazır win-x64 çıktısı için .NET 10 **Windows Desktop Runtime** gerekir. Tüm `publish` klasörünü birlikte kopyalayın ve `ProjectBrain.Desktop.exe` dosyasını çalıştırın. Tek başına EXE yeterli değildir. Kaynak kodundan çalıştırmak için aşağıdaki bölümü kullanın.

### Kaynaktan çalıştırma

- Windows x64 ve .NET 10 hedefini destekleyen SDK.
- Visual Studio 2026 ile çalışılacaksa **.NET desktop development** iş yükü.
- DevExpress WinForms 26.1.7 paketlerine erişim veren yapılandırılmış bir NuGet kaynağı. Paketler `DevExpress.Win`, `DevExpress.Win.BonusSkins` ve `DevExpress.Win.Dialogs`. Lisans veya deneme süresini kontrol edin.
- Git, depoyu klonlamak veya isteğe bağlı Git özellikleri için kullanılır. Elle proje yönetimi Git gerektirmez.

Çözümün kök dizininde PowerShell üzerinden çalıştırın.

```powershell
dotnet restore ProjectBrainLite.slnx
dotnet build ProjectBrainLite.slnx -c Release --no-restore
dotnet run --project src/ProjectBrain.Desktop/ProjectBrain.Desktop.csproj -c Release --no-build
```

Yerel Windows dağıtımı oluşturmak için aşağıdaki komutu çalıştırın.

```powershell
dotnet publish src/ProjectBrain.Desktop/ProjectBrain.Desktop.csproj -c Release -r win-x64 /p:PublishProfile=LocalWin64
```

Çıktı dizini `src/ProjectBrain.Desktop/bin/Release/net10.0-windows/win-x64/publish/`. Bu komut yerel dosyalar üretir. Ayrı kurulum sihirbazı kaynakları `src/ProjectBrain.Setup` ve `installer/build-setup.ps1` altında bulunur.

## Veri, yedek ve gösterim profili

Veritabanı ilk açılışta `%LOCALAPPDATA%\ProjectBrainLite\projectbrain.db` konumunda oluşturulur. EF Core geçişleri otomatik uygulanır. Projeler aynı SQLite dosyasında proje kimliğiyle ayrılır. Tema ve son proje seçimi gibi tercihler veritabanının yanındaki `.workspace` dizininde tutulur.

**Settings → Create backup** ile tüm veritabanını yedekleyin. Geri yükleme etkin veritabanını değiştirir. Önce diğer örnekleri kapatın, güvenilir bir `.bak` dosyası seçin ve onay ekranını inceleyin. Güncel veritabanının güvenlik kopyası alınır. Veritabanı yedeğine klasörler, kullanıcı tercihleri ve Windows kimlik bilgileri dahil değildir.

Kişisel veritabanından ayrı bir gösterim açmak için `publish` dizininde aşağıdaki komutları kullanın. Aynı veriyi yeniden açmak için oluşturulan kimliği saklayın. Geçici dizin kalıcı yedek değildir.

```powershell
$id = [Guid]::NewGuid().ToString('N')
.\ProjectBrain.Desktop.exe --qa-profile $id
```

## Yerel analiz, istem ve yapay zekâ

**Analyzer** kayıtlı verilerden deterministik bir puan hesaplar. Gecikme, engel, açık sorun ve hareketsizlik kesintileri [puanlama kurallarında](PROJECT.md) açıklanmıştır. **Prompt Generator** seçilen bağlamdan Codex, ChatGPT veya oturum devri için düzenlenebilir metin üretir. Bu işlemler model, internet ve bağlı klasör olmadan çalışır.

**AI Assistant** gerçek bir model kullanır. Proje özeti, sonraki adım, riskler, çözüm önerisi, geliştirme planı ve ilerleme açıklaması için kısayollar sunar.

1. Yerel kullanım için Ollama’yı kurup çalıştırın. `ollama list` ile kurulu modelleri kontrol edin. Gösterimde kullanılan model eksikse ve indirmek istiyorsanız `ollama pull qwen2.5:1.5b` komutunu çalıştırın. İlk indirme ağ erişimi gerektirir.
2. **AI Assistant → Test connection** ile yerel hizmeti sınayın. Listeden kurulu modeli seçin. **Settings** üzerinden varsayılan yerel modeli kaydedebilirsiniz.
3. Örneğin bir göreve destek kodu ekleyip “Barkod testi için açılan destek kaydının kodu nedir?” diye sorun. **Ctrl+Enter** ile gönderin. Yanıtı kayıtlarla karşılaştırın. **Save as memory** ile yalnızca seçilen ve onaylanan yanıtı doğrulanmamış öneri olarak kaydedin.
4. Bağlantı kurulamazsa Ollama hizmetini ve seçili modelin kurulu olduğunu kontrol edin. İsteği iptal edebilir veya yeniden deneyebilirsiniz. Model kapalıyken çevrimdışı işlevler kullanılabilir.

İsteğe bağlı OpenAI erişimi için **Settings → Manage API key** kullanılır. Anahtar Windows Credential Manager içinde tutulur. Bulut isteğinden önce gönderilecek metni inceleyin. Parolaları, anahtarları ve kişisel verileri paylaşmayın. Otomatik maskeleme bütün hassas verileri tanımayabilir. Özel klasör analizi için [yerel model tanımı](docs/ollama/ProjectBrainAnalyst.Modelfile) mevcuttur.

## Test ve doğrulama

Release derlemesinden sonra çalıştırın.

```powershell
dotnet test ProjectBrainLite.slnx -c Release --no-build
dotnet format ProjectBrainLite.slnx --verify-no-changes --no-restore
dotnet list ProjectBrainLite.slnx package --vulnerable --include-transitive --no-restore
```

Canlı model denetimi için Ollama üzerinde `qwen2.5:1.5b` kurulu olmalıdır. Ayrı bir PowerShell oturumunda aşağıdaki komutları kullanın. Olağan test çalıştırması canlı modele ihtiyaç duymaz.

```powershell
$env:PROJECTBRAIN_LIVE_UI = '1'
$env:PROJECTBRAIN_UI_CAPTURE = Join-Path $env:TEMP 'ProjectBrain-Captures'
dotnet test tests/ProjectBrain.Desktop.Tests -c Release --no-build
```

Son doğrulanan Release çalıştırmasında **224 uygulama ve 10 masaüstü testi** geçti. Yerel model çağrısı ve PDF dışa aktarma doğrulandı. Test sonuçları bu çalışma kopyasına aittir. Fiziksel Kanban sürüklemesi, monitörler arası DPI geçişi, temiz makine kurulumu ve canlı bulut isteği ayrı doğrulama gerektirir.

## Mimari

| Proje | Sorumluluk |
| --- | --- |
| `ProjectBrain.Domain` | Proje, görev, karar ve durum kuralları |
| `ProjectBrain.Application` | Kullanım senaryoları, depo arayüzleri, analiz, proje bağlamı ve istem hazırlama |
| `ProjectBrain.Infrastructure` | EF Core, SQLite geçişleri, yedekleme, arama, Ollama ve OpenAI sağlayıcıları |
| `ProjectBrain.Desktop` | DevExpress WinForms, hizmet bağlantıları, tema ve PDF dışa aktarma |
| `ProjectBrain.Tests` ve `ProjectBrain.Desktop.Tests` | Alan, kalıcılık, bütünleşme, masaüstü ve gösterim testleri |

## Geliştirme iş akışı

Her tutarlı değişiklik için ayrı dal ve taslak çekme isteği kullanın. Doğrudan `main` dalına göndermeyin, paylaşılan geçmişi yeniden yazmayın. Gizli bilgileri, yerel veritabanlarını ve yedekleri depoya eklemeyin. Doğrulama ve CI sonuçlarını yalnızca ilgili çalıştırma kayıtlarına dayanarak bildirin.
