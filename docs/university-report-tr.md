# Üniversite Proje Raporu Taslağı

**Kapak bilgileri:** Üniversite, bölüm, ders, danışman, öğrenci adı/numarası ve teslim tarihi öğrenci tarafından doldurulacaktır. Bu bilgiler depoda doğrulanamadığı için uydurulmamıştır.

## Özet ve problem tanımı

Birden çok yazılım projesinde görevler, karar gerekçeleri ve geliştiriciye aktarılan bağlam farklı dosyalara dağılabilir. Project Brain Lite, bu bilgileri proje kimliği altında ilişkilendirerek çevrim dışı durum takibi, karar hafızası, öneri ve oryantasyon paketi üretimi sağlamayı amaçlar. Bu rapor, 2026-12-13 tarihindeki **backend** durumunu anlatır; masaüstü arayüzü henüz yapılmamıştır.

## Hedefler ve teknoloji yığını

- Proje, kilometre taşı, görev, bilgi, teknik karar ve kanıt kayıtlarını doğrulamalı CRUD ve geri alınabilir arşivleme ile yönetmek.
- Bağımlılık döngülerini engellemek; `Completed` ile `Verified` durumlarını ayırmak; belirlenimci ilerleme ve sonraki adım önerileri üretmek.
- SQLite üzerinde proje yalıtımı, sürüm kontrollü yazma, migration, yedekleme/geri yükleme ve yeniden başlatma sonrası kalıcılık sağlamak.
- Yerel istem taslaklarını çevrim dışı üretmek; isteğe bağlı OpenAI iyileştirmesini açık onaya bağlamak.
- C# / .NET SDK 10.0.402, EF Core 10, SQLite, xUnit, Git/GitHub kullanmak. Visual Studio 2026 ve DevExpress WinForms hedeflenen arayüz ortamıdır; bu depoda arayüz projesi yoktur.

## Proje adı

**Yapay Zekâ Destekli Yazılım Projesi Bilgi ve Geliştirici Oryantasyon Sistemi (Project Brain Lite)**

## Amaç ve kapsam

Project Brain Lite, bir yazılım geliştiricinin birden fazla projedeki görevleri, kilometre taşlarını, teknik kararları, bilgi notlarını, kanıt bağlantılarını ve proje geçmişini yerel olarak yönetmesini amaçlar. Temel işlevler internet ve yapay zekâ olmadan çalışır. OpenAI entegrasyonu yalnızca kullanıcının önizleyip onayladığı istem taslağını isteğe bağlı olarak iyileştirir.

Takım hesapları, bulut senkronizasyonu, otomatik GitHub senkronizasyonu ve otonom kod çalıştırma MVP kapsamı dışındadır.

## Nesne yönelimli tasarım

Çözüm dört sınır üzerine kurulmuştur: Domain, Application, Infrastructure ve planlanan WinForms sunum katmanı. `SoftwareProject`, `ProjectTask`, `Milestone`, `TechnicalDecision` ve `ActivityEvent` sınıfları kimlik ve iş kurallarını kapsüller. Örneğin yalnızca Completed durumundaki bir görev Verified olabilir; Blocked görev için gerekçe zorunludur. Arayüzler (`ITaskStore`, `IActivityEventStore`, `IAiPromptEnhancer`) bağımlılıkların ters çevrilmesini sağlar.

```mermaid
classDiagram
  SoftwareProject "1" --> "*" Milestone
  SoftwareProject "1" --> "*" ProjectTask
  SoftwareProject "1" --> "*" KnowledgeEntry
  SoftwareProject "1" --> "*" TechnicalDecision
  SoftwareProject "1" --> "*" EvidenceReference
  SoftwareProject "1" --> "*" ActivityEvent
  Milestone "0..1" <-- "*" ProjectTask
  ProjectTask "*" --> "*" ProjectTask : prerequisite
```

## Mimari ve veritabanı

Domain katmanı EF Core, dosya sistemi, ağ ve kullanıcı arayüzünden bağımsızdır. Application katmanı kullanım senaryolarını ve portları tanımlar. Infrastructure katmanı EF Core/SQLite, dosya aktarımı, Windows Credential Manager ve OpenAI Responses API adaptörlerini uygular.

```mermaid
erDiagram
  PROJECTS ||--o{ MILESTONES : owns
  PROJECTS ||--o{ TASKS : owns
  MILESTONES ||--o{ TASKS : groups
  TASKS ||--o{ TASK_DEPENDENCIES : depends
  PROJECTS ||--o{ KNOWLEDGE : owns
  PROJECTS ||--o{ DECISIONS : owns
  PROJECTS ||--o{ EVIDENCE : owns
  TASKS ||--o{ EVIDENCE : supports
  PROJECTS ||--o{ ACTIVITY_EVENTS : records
  PROJECTS ||--|| PROJECT_DEVELOPMENT_PHASES : has
  KNOWLEDGE ||--o{ KNOWLEDGE_TAGS : labels
```

SQLite şeması sekiz ileri yönlü migration ile yönetilir. Yabancı anahtarlar, CHECK kısıtları, proje kapsamı, normalize bilgi etiketleri ve optimistic concurrency `Revision` alanları veri bütünlüğünü korur. Başlatma sırasında `quick_check` ve `foreign_key_check` uygulanır; migration öncesi çevrim içi yedek alınır. Geliştirme aşaması proje başına bire bir kayıttır ve proje yaşam döngüsünden ayrıdır.

## CRUD, kapsülleme ve çok biçimlilik

`ProjectWorkspaceService`, `PlanningWorkspaceService` ve `KnowledgeWorkspaceService` kullanım senaryolarını yönetir. Proje, görev, kilometre taşı, bilgi, karar ve kanıt kayıtları oluşturulur, okunur ve güncellenir. Çocuk kayıtların silinmesi yerine arşivlenmesi, ilişkileri ve etkinlik geçmişini korur; geri yükleme kuralları uygulama katmanında uygulanır. Proje kapsamlı depolar ve yabancı anahtarlar başka projenin kayıtlarının kullanılmasını engeller.

`ProjectDevelopmentPhaseState.ChangePhase` geçiş kurallarını kendi içinde korur. Gerçek kodda aşama değerleri şu enum ile sınırlandırılır:

```csharp
public enum ProjectDevelopmentPhase
{
    Unknown = 0,
    Requirements = 1,
    Design = 2,
    Implementation = 3,
    Testing = 4
}
```

`ProjectDevelopmentPhaseService.ChangeAsync` beklenen `Revision` değerini denetler, geçersiz geçişi `InvalidProjectDevelopmentPhaseTransitionException` ile bildirir ve depoya yalnızca geçerli durumu yazar. `IProjectDevelopmentPhaseStore`, `ITaskStore` ve `IAiPromptEnhancer` gibi arayüzler, aynı kullanım senaryosunun gerçek SQLite uygulaması veya test ikamesiyle çalışmasını sağlayan çok biçimliliği gösterir. `List<TaskSnapshot>`, `IReadOnlyList<NextAction>` ve `VersionedAggregate<T>` koleksiyon/generic kullanımına örnektir. İstisna işleme, doğrulama ve işlem sınırları başarısız yazmanın kısmi veri bırakmasını önler.

## Geliştirme aşaması ve veri aktarımı

Aşama sırası `Unknown → Requirements → Design → Implementation → Testing` şeklindedir. İleri geçişler ve bir adım geri dönüş desteklenir; uygunsuz sıçramalar reddedilir. Dashboard ve proje özeti aşamayı gösteren backend sözleşmelerine sahiptir. Onboarding JSON şeması v3 aşamayı taşır; v1/v2 içe aktarma eski paketlerle uyumludur. İçe aktarma yeni kimlikler üretir ve ilişkileri işlem içinde yeniden eşler. Dosyalar 5 MiB sınırı, katı alan şeması, ilişki doğrulaması ve reparse-point denetimiyle işlenir. Dışarı aktarılan içeriğin gizliliği yine de insan incelemesi gerektirir.

## Mühendislik güçlükleri ve çözümler

- Eşzamanlı düzenlemelerde zaman damgası çakışabilir: proje ve görev yazımları artan tamsayı `Revision` kullanır; beklenmeyen sürüm açık çatışma hatası üretir.
- Eski SQLite verisi yeni kurallara uymayabilir: ilk migration değiştirilmeden tutulur, yeni migration'lar ileri eklenir ve güncelleme öncesi yedek alınır.
- WAL dosyası meşgulken geri yükleme veri kaybı riski taşır: restore, checkpoint sonucunu denetler ve tamamlanmayan checkpoint'te aktif veritabanını değiştirmez.
- Yedek hedefi başka süreç tarafından oluşturulabilir: yedek önce geçici dosyaya yazılır, hedefe üzerine yazmayan atomik taşıma uygulanır.
- Çevrim dışı gereksinimi ile AI özelliği birlikte istenir: temel istem ve öneri üretimi yereldir; OpenAI çağrısı isteğe bağlı ve açık onaylıdır.

## Yapay zekâ ve güvenlik

Çevrim dışı istem üretimi özellik, hata düzeltme, refactor ve test şablonlarını deterministik olarak oluşturur. Sır riski taraması savunma katmanıdır fakat kesin garanti değildir. OpenAI çağrısı için açık bağlam onayı gerekir; risk bulgusu bulunan taslak gönderilmez. API anahtarı SQLite yerine Windows Credential Manager içinde tutulur. İstek HTTPS, timeout, iptal, sınırlı retry ve `store: false` kullanır. Başarısız ağ çağrısı yerel taslağı silmez.

İçe aktarılan JSON, URL ve AI çıktısı güvenilmeyen içerik olarak kabul edilir ve otomatik çalıştırılmaz. SQLite ve yedekler varsayılan olarak şifreli değildir.

## Test ve performans

2026-12-13 tarihinde `dotnet test ProjectBrainLite.slnx --configuration Release --no-restore --verbosity quiet` komutu ile **180/180 test** geçmiştir. Testler domain kuralları, gerçek SQLite migration/yeniden başlatma, iki bağımsız projenin tam backend yaşam döngüsü, proje yalıtımı, concurrency, bağımlılık döngüleri, geri alınabilir arşivleme, bilgi etiketi aktarımı, timeline, yedek/geri yükleme, bozuk yabancı anahtar, meşgul WAL checkpoint, yedek hedefi yarış durumu, onboarding v1/v2/v3 ve sahte HTTP ile OpenAI hata durumlarını kapsar. 150 görev ve 20 kilometre taşı içeren temsili veri kümesinde sıcak dashboard backend çağrısı önceki ölçümde 11,01 ms bulunmuştur; bu çevrimde yeniden ölçülmemiştir.

## Mevcut sınırlamalar ve gelecek çalışma

DevExpress WinForms uygulaması, kurulum paketi, gerçek ekran görüntüleri ve F01–F11 kullanıcı kabul testleri henüz yoktur; bu nedenle proje tamamlanmış masaüstü ürünü olarak sunulamaz. DevExpress sürüm/lisans doğrulamasından sonra sunum katmanı, erişilebilirlik, temiz makine ve gerçek Windows ACL/izin senaryoları tamamlanmalıdır.

## Ekran görüntüleri

Bu bölüme yalnızca çalışan DevExpress uygulamasından alınan gerçek ekran görüntüleri eklenecektir. Mevcut aşamada görüntü eklenmemiştir; yapay veya başka uygulamaya ait görseller kanıt olarak kullanılmayacaktır.

## Kaynak kod, GitHub ve başvurular

Kaynak depo: [alaamadii/theProbrain](https://github.com/alaamadii/theProbrain). Başlangıç birleşimi PR #22, `ba30825e6a8249bb7497f39930b2aeac77809bb4`; bu rapordaki ek backend çalışması yerel özellik dalındadır. Teknik başvurular: [Microsoft .NET](https://learn.microsoft.com/dotnet/), [EF Core](https://learn.microsoft.com/ef/core/), [SQLite](https://www.sqlite.org/docs.html), ve üniversitenin `the final project.pdf` gereksinim belgesi.

## Sonuç

Veri modeli, uygulama servisleri, kalıcılık, doğrulama ve otomatik backend kabul yolculuğu uygulanmıştır. Üniversite teslimi için DevExpress arayüzü, çalıştırılabilir masaüstü uygulaması, gerçek ekran görüntüleri, kurulum ve canlı kullanıcı kabul gösterimi gereklidir.
