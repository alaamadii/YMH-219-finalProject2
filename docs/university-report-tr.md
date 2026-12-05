# Üniversite Proje Raporu Taslağı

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
```

SQLite şeması beş ileri yönlü migration ile yönetilir. Yabancı anahtarlar, CHECK kısıtları, proje kapsamı, normalize bilgi etiketleri ve optimistic concurrency revision alanları veri bütünlüğünü korur. Başlatma sırasında bütünlük kontrolü ve migration öncesi çevrim içi yedek alınır.

## Yapay zekâ ve güvenlik

Çevrim dışı istem üretimi özellik, hata düzeltme, refactor ve test şablonlarını deterministik olarak oluşturur. Sır riski taraması savunma katmanıdır fakat kesin garanti değildir. OpenAI çağrısı için açık bağlam onayı gerekir; risk bulgusu bulunan taslak gönderilmez. API anahtarı SQLite yerine Windows Credential Manager içinde tutulur. İstek HTTPS, timeout, iptal, sınırlı retry ve `store: false` kullanır. Başarısız ağ çağrısı yerel taslağı silmez.

İçe aktarılan JSON, URL ve AI çıktısı güvenilmeyen içerik olarak kabul edilir ve otomatik çalıştırılmaz. SQLite ve yedekler varsayılan olarak şifreli değildir.

## Test ve performans

2026-12-05 tarihinde Release derlemesi sıfır uyarıyla tamamlanmış, 131 otomatik test geçmiştir. Testler domain kuralları, gerçek SQLite migration/yeniden başlatma, proje izolasyonu, concurrency, bağımlılık döngüleri, geri alınabilir alt kayıt arşivleme, bilgi etiketi aktarımı, timeline, yedek/geri yükleme, erişilemeyen yollar, benzetimli disk doluluğu/yazma hataları, başlatma kesintisi ve değiştirme sonrası otomatik geri alma, onboarding v1/v2 round-trip ve sahte HTTP ile OpenAI hata durumlarını kapsar. 150 görev ve 20 kilometre taşı içeren temsili veri kümesinde sıcak dashboard backend çağrısı 11,01 ms ölçülmüştür.

## Mevcut sınırlamalar ve gelecek çalışma

DevExpress WinForms uygulaması, kurulum paketi, gerçek ekran görüntüleri ve F01–F11 kullanıcı kabul testleri henüz yoktur; bu nedenle proje tamamlanmış masaüstü ürünü olarak sunulamaz. DevExpress sürüm/lisans doğrulamasından sonra sunum katmanı, erişilebilirlik, temiz makine ve gerçek Windows ACL/izin senaryoları tamamlanmalıdır.

## Ekran görüntüleri

Bu bölüme yalnızca çalışan DevExpress uygulamasından alınan gerçek ekran görüntüleri eklenecektir. Mevcut aşamada görüntü eklenmemiştir; yapay veya başka uygulamaya ait görseller kanıt olarak kullanılmayacaktır.
