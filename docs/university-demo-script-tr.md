# Canlı demo senaryosu — hazırlık

**13 Aralık 2026 güncellemesi:** Üniversite föyündeki 30 günlük deneme önerisi, DevExpress WinForms EULA §1.4'ün denemeyle uygulama/proje oluşturma yasağıyla çelişiyor. Uygulama standart WinForms ile geliştirilmiştir; akademik DevExpress ölçütünü karşılamaz. Yerel başlatma ve proje değiştirme testi doğrulandı; aşağıdaki tüm modal adımların gerçek kullanıcı kabulü henüz kaydedilmedi. Gerçek OpenAI çağrısı, lisans dosyası veya hassas kullanıcı verisi gösterilmemelidir.

Bu dosya sunum konuşmacısına doğrulanmış otomatik testleri ve manuel gösterim adımlarını ayırmak için hazırlanmıştır. Çalıştırılabilir masaüstü dosyası `src/ProjectBrain.Desktop/bin/Release/net10.0-windows/win-x64/publish/ProjectBrain.Desktop.exe` konumundadır. Temiz test verisiyle açın; ekran görüntülerinde anahtar veya hassas veri bulunmasın.

1. `dotnet --info` ile .NET 10 ortamını gösterin; `ProjectBrainLite.slnx` içindeki Domain, Application, Infrastructure, Desktop ve Tests projelerini açın.
2. `docs/university-report-tr.md` ERD'sini ve `ProjectBrainDbContext` tablolarını gösterin. Sekiz migration ve `Revision`/FK kurallarını açıklayın.
3. `ProjectDevelopmentPhaseState` ve `ProjectDevelopmentPhaseService` üzerinden geçerli geçiş, tek adım geri dönüş ve tipli hata örneğini anlatın.
4. `dotnet test tests/ProjectBrain.Tests/ProjectBrain.Tests.csproj --configuration Release --filter FullyQualifiedName~BackendLifecycleAcceptanceTests` çalıştırın. Test kodunda iki proje, görevler, bağımlılık döngüsü, phase, bilgi/karar/kanıt, Completed/Verified, dashboard, What's Next, prompt, export/import, yeniden açma, yedek/geri yükleme ve yalıtım assertion'larını sırayla gösterin.
5. `LocalDatabaseRecoveryService` içindeki bütünlük, FK ve WAL checkpoint denetimlerini gösterin. Gerçek veri dosyası veya API anahtarı açmayın.
6. Açıkça belirtin: OpenAI adaptörü sahte HTTP ile test edilmiştir; gerçek API çağrısı yapılmamıştır. Masaüstü penceresi açılma ve proje değiştirme testi geçmiştir; diğer manuel adımları yalnızca canlı denendiğinde başarılı olarak anlatın.

**Masaüstü demo kontrol listesi (manuel kabul bekliyor):** Yeni proje oluşturun; ikinci projeye geçip ilk projenin görevlerinin görünmediğini gösterin. Aşama değiştirin; kilometre taşı/görev ekleyin, geçersiz durum geçişi ve bağımlılık döngüsü geri bildirimini gösterin. Bilgi, etiket, karar ve kanıt ekleyin; kanıtın görevi otomatik Verified yapmadığını doğrulayın. Dashboard ve timeline'ı açın; yerel istem üretip kopyalayın. API onayını gösterin ama gerçek çağrı yapmayın. Proje özeti/JSON dışa-içe aktarma ve yedekleme/geri yükleme onaylarını ayrı test verisiyle deneyin. Uygulamayı kapatıp açın; kalıcılığı kontrol edin. Bu adımlar tamamlanmadan F01–F11 kabulü geçmiş sayılmamalıdır.
