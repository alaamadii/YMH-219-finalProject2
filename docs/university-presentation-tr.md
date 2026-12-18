# Project Brain Lite — Sunum içeriği

> **Lisans ve gösterim notu (13 Aralık 2026):** Akademik föy 30 günlük DevExpress denemesini önerirken resmi WinForms EULA §1.4 denemeyle uygulama/proje oluşturmayı yasaklıyor. Uygulama standart WinForms ile geliştirilmiştir; zorunlu DevExpress ölçütünü karşılamaz. Güncel Release testi 185/185 geçmiştir. Yürütülebilir dosya yerel Windows ortamında açılıp çıkış kodu 0 ile kapanmıştır. Tüm modal iş akışlarının manuel gösterimi ve gerçek ekran görüntüleri hâlâ gereklidir.

> Durum: 2026-12-13 itibarıyla backend ve standart WinForms masaüstü uygulaması vardır. DevExpress arayüzü ve gerçek ekran görüntüleri yoktur.

## 1. Problem ve çözüm

Projelerde görev durumu, karar gerekçesi ve oryantasyon bilgisi dağınık kalır. Project Brain Lite, bunları proje kimliği altında yerel veritabanında birleştirir. İlerleme, engeller, sonraki adımlar ve bilgi aktarımı internet olmadan çalışır.

## 2. Mimari

Domain iş kurallarını, Application kullanım senaryolarını ve arayüz sözleşmelerini, Infrastructure EF Core/SQLite ile dosya ve AI adaptörlerini içerir. `ProjectBrain.Desktop` standart WinForms sunum ve bağımlılık oluşturma katmanıdır; Application servislerini çağırır. Gelecekte lisanslı DevExpress kontrolleri bu katmanda değerlendirilebilir.

## 3. Nesne yönelimli ilkeler

`SoftwareProject`, `ProjectTask` ve `ProjectDevelopmentPhaseState` kapsüllenmiş durum ve kurallar taşır. `IProjectDevelopmentPhaseStore`, `ITaskStore` ve `IAiPromptEnhancer` arayüzleri çok biçimli adaptör kullanımını sağlar. `VersionedAggregate<T>` generic; görev ve öneri listeleri koleksiyon örnekleridir. Tipli istisnalar geçersiz geçiş ve eşzamanlı yazma çatışmasını ayırır.

## 4. Veritabanı ve ERD

`projects` ana kayıttır; milestones, tasks, knowledge, decisions, evidence ve activity events proje kapsamında bağlıdır. Tasks arası dependency ilişkisi ve knowledge tags tabloları bulunur. `project_development_phases` proje başına bire birdir. EF Core 10 / SQLite sekiz migration, FK/CHECK kısıtları ve revision alanları kullanır. ERD, [Türkçe raporda](university-report-tr.md) yer alır.

## 5. Uygulanmış backend iş akışı

İki proje açılır; kilometre taşı/görevler, öncelikler ve bağımlılıklar eklenir; döngü engellenir. Aşama değiştirilir, bilgi/karar/kanıt eklenir. `Completed` ve `Verified` ayrılır. Dashboard ve belirlenimci What's Next sorgulanır. Yerel istem, onboarding export/import ve yedek/geri yükleme çalıştırılır. Yeniden açılan SQLite veritabanında proje yalıtımı doğrulanır. Bu yolculuk `BackendLifecycleAcceptanceTests` içinde otomatik test edilmiştir.

## 6. Yapay zekâ

Yerel istem üretimi çevrim dışıdır. OpenAI Responses API adaptörü yalnızca açık onaylı taslağı sabit HTTPS uç noktasına gönderebilir. API anahtarı Windows Credential Manager içindedir. Gerçek hesap/ağ çağrısı bu çevrimde yapılmamıştır; canlı maliyet ve onay arayüzü beklemededir.

## 7. Güvenlik ve doğrulama

Proje kapsamlı anahtarlar, giriş doğrulaması, optimistic concurrency, güvenli JSON aktarımı, SQLite bütünlük kontrolü ve çevrim içi yedekleme kullanılır. Meşgul WAL checkpoint ve bozuk FK geri yüklemeyi durdurur. Release test takımı 180/180 geçti; tam son kapılar ve elle Windows ACL kontrolü final raporda belirtilir. SQLite/yedekler varsayılan olarak şifreli değildir.

## 8. Beklenen masaüstü gösterim sırası

DevExpress lisansı ve UI tamamlandıktan sonra: proje seçimi → yeni proje → aşama → kilometre taşı/görev → bağımlılık/öncelik → bilgi/karar/kanıt → Dashboard/What's Next → yerel istem ve isteğe bağlı AI onayı → onboarding aktarımı → yedek/geri yükleme. Bu sıralama **planlanan UI demosudur**, mevcut çalıştırılabilir ekran kanıtı değildir.

## 9. Sınırlamalar ve sonraki adım

DevExpress UI, installer, ekran görüntüleri, temiz makine ve F01–F11 canlı kabul eksiktir. Sonraki uygulama aşaması, yetkili DevExpress kullanımı sağlandığında WinForms kabuğu ve Application servislerinin bağlanmasıdır.
