# Canlı demo senaryosu — hazırlık

**13 Aralık 2026 güncellemesi:** Üniversite föyündeki 30 günlük deneme önerisi, DevExpress WinForms EULA §1.4'ün denemeyle uygulama/proje oluşturma yasağıyla çelişiyor. 26.1.7 Trial kurulu olsa da masaüstü uygulaması ve gerçek ekran görüntüsü henüz yoktur. Aşağıdaki senaryo yalnızca doğrulanmış backend gösterimidir; gerçek OpenAI çağrısı, lisans dosyası veya kullanıcı verisi gösterilmemelidir.

Bu dosya sunum konuşmacısına gerçek backend kanıtı ile gelecekteki UI gösterimini ayırmak için hazırlanmıştır. Depoda çalıştırılabilir masaüstü kabuğu bulunmadığından şu anki canlı teknik gösterim test/komut satırı temellidir.

1. `dotnet --info` ile .NET 10 ortamını gösterin; `ProjectBrainLite.slnx` içindeki Domain, Application, Infrastructure ve Tests projelerini açın.
2. `docs/university-report-tr.md` ERD'sini ve `ProjectBrainDbContext` tablolarını gösterin. Sekiz migration ve `Revision`/FK kurallarını açıklayın.
3. `ProjectDevelopmentPhaseState` ve `ProjectDevelopmentPhaseService` üzerinden geçerli geçiş, tek adım geri dönüş ve tipli hata örneğini anlatın.
4. `dotnet test tests/ProjectBrain.Tests/ProjectBrain.Tests.csproj --configuration Release --filter FullyQualifiedName~BackendLifecycleAcceptanceTests` çalıştırın. Test kodunda iki proje, görevler, bağımlılık döngüsü, phase, bilgi/karar/kanıt, Completed/Verified, dashboard, What's Next, prompt, export/import, yeniden açma, yedek/geri yükleme ve yalıtım assertion'larını sırayla gösterin.
5. `LocalDatabaseRecoveryService` içindeki bütünlük, FK ve WAL checkpoint denetimlerini gösterin. Gerçek veri dosyası veya API anahtarı açmayın.
6. Açıkça belirtin: OpenAI adaptörü sahte HTTP ile test edilmiştir; gerçek API çağrısı yapılmamıştır. UI ekranlarını gösteriyormuş gibi davranmayın.

**Gelecekteki masaüstü demo:** Proje listesi ve oluşturma; aşama; planlama; bilgi ve kanıt; dashboard/öneriler; yerel istem; onaylı AI; onboarding; yedekleme. Bu adımlar UI ve lisans tamamlandığında canlı olarak doğrulanmalıdır.
