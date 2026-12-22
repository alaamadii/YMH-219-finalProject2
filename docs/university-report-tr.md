# ProjectBrain Lite – Yapay Zekâ Destekli Proje, Görev ve Bilgi Yönetim Sistemi

YMH219 • Nesne Tabanlı Programlama | Dönem projesi

## İçindekiler

- Özet (s. 3)
- 1. Giriş ve Projenin Amacı (s. 3)
- 2. Problem Tanımı ve Çözüm Yaklaşımı (s. 3)
- 3. Kullanılan Teknolojiler (s. 4)
- 4. Sistem Gereksinimleri (s. 4)
- 5. Yazılım Mimarisi (s. 5)
- 6. Nesne Tabanlı Programlama İlkeleri (s. 6)
- 6.2. Kapsülleme ve Durum Geçişleri (s. 7)
- 6.3. Arayüzler ve Çok Biçimlilik (s. 7)
- 6.4. Koleksiyonlar ve Genel Türler (s. 7)
- 6.5. İstisna Yönetimi (s. 7)
- 7. Veritabanı Tasarımı (s. 8)
- 7.1. Kalıcılık ve Veri Bütünlüğü (s. 9)
- 8. Uygulama Modülleri (s. 10)
- 8.1. Proje sihirbazı ve proje ayrıntıları (s. 10)
- 8.2. Genel Bakış ve Görev Listesi (s. 11)
- 8.3. Kanban ve Kilometre Taşları (s. 12)
- 8.4. Proje Belleği ve Zaman Çizelgesi (s. 13)
- 8.5. Proje Analizi (s. 14)
- 9. Yapay Zekâ Entegrasyonu (s. 15)
- 9.4. İstem Hazırlama ve Raporlama (s. 16)
- 10. Testler ve Doğrulama (s. 17)
- 11. Karşılaşılan Problemler ve Çözümleri (s. 18)
- 12. Kurulum ve Kullanım (s. 19)
- 13. Sonuç ve Gelecek Çalışmalar (s. 20)
- 14. Yapay Zekâ Araçlarının Kullanımı (s. 20)
- 15. GitHub Bağlantısı ve Kaynakça (s. 21)

## Özet

Yazılım geliştirme sürecinde bir görevin hangi aşamada olduğunu bilmek, çalışmaya kaldığı yerden devam etmek için her zaman yeterli değildir. Kararın gerekçesi, önceki denemeler ve beklenen dış yanıtlar farklı ortamlarda kalabilir. ProjectBrain Lite bu bilgileri aynı proje altında birleştiren, Windows üzerinde çalışan bir masaüstü uygulamasıdır.

Uygulama, proje klasörü bağlanmadan kullanılabilir. Görevler, kilometre taşları, teknik kararlar ve sorunlar yerel bir SQLite veritabanına kaydedilir. Analiz bileşeni, hesaplanabilir göstergeler üretir. İsteğe bağlı model çağrısı ise seçilmiş proje kayıtlarına ilişkin doğal dil sorularını yanıtlar. Böylece model çalışmadığında da planlama, analiz ve raporlama sürdürülebilir.

Çalışmanın değerlendirilmesinde otomatik testlerin yanı sıra bir kütüphane yazılımı projesi kullanılmıştır. Beş görevden birinin tamamlandığı bu örnekte ilerleme %20, proje sağlık puanı 78 olarak hesaplanmıştır. Yerel dil modeli, engellenen göreve ait destek kodunu doğru vermiştir. Bu tek örnek, tüm model yanıtlarının doğru olacağını göstermez.

## 1. Giriş ve Projenin Amacı

Bir geliştirme oturumu sona erdiğinde sonraki oturuma aktarılması gereken bilgi, çoğu kez kaynak kodunda yer almaz. Örneğin barkod okuyucunun sınanması için açılan destek kaydı, ilgili görevin neden beklediğini açıklarken kod değişikliği geçmişi bu bilgiyi içermeyebilir.

Projenin amacı, öğrencinin veya tek başına çalışan geliştiricinin iş planını, aldığı kararları ve bu kararların dayanaklarını birlikte izleyebilmesini sağlamaktır. Kullanıcı, bir sonraki adımı seçerken önerinin hangi kayıtlara dayandığını inceleyebilir.

## 2. Problem Tanımı ve Çözüm Yaklaşımı

Kampüs Kütüphanesi örneğinde kabul testi barkod testine bağlıdır. Barkod okuyucunun USB bağlantısı kesildiğinde sorun kaydı, görev engeli ve kabul testinin ön koşulu birlikte değerlendirilmelidir. Aksi hâlde kullanıcı, henüz başlatamayacağı bir işi öncelikli görebilir.

Çözüm üç işlemi birbirinden ayırır. Kullanıcı veriyi kaydeder, uygulama ilerleme ve risk göstergelerini hesaplar, dil modeli ise yalnızca kullanıcı bir soru yönelttiğinde kayıtları yorumlar. Bir model yanıtı görev durumunu değiştiremez. Yanıtın proje belleğine eklenmesi ayrıca onay gerektirir.

## 3. Kullanılan Teknolojiler

Projenin masaüstü arayüzü C# ve Windows Forms ile geliştirilmiştir. Veri erişimi ve iş kuralları ayrı projelerde tutulduğundan bir görev geçişi, arayüz açılmadan da sınanabilir. Aşağıdaki bileşenler çözüm dosyasında, proje başvurularında ve uygulama kodunda doğrulanmıştır [2, 6].

Bileşen | Projede üstlendiği görev
--- | ---
C# ve .NET 10 | Alan sınıfları, asenkron hizmetler ve Windows masaüstü uygulaması.
DevExpress WinForms 26.1.7 | XtraForm, GridControl, GridView, XtraTabControl, SparklineEdit ve düzenleme denetimleri.
EF Core ve SQLite | Nesne eşleme, şema geçişleri, sorgulama, ilişkisel bütünlük ve dosya tabanlı kalıcılık.
Ollama ve HttpClient | Yerel model listesinin alınması ve kullanıcı sorularının yerel modele iletilmesi.
Git ve GitHub | Kaynak kodunun sürümlenmesi ve değişiklik geçmişinin tutulması.
xUnit ve .NET test araçları | Alan kuralları, veri erişimi ve gerçek Windows Forms denetimlerinin sınanması.

## 4. Sistem Gereksinimleri

### 4.1. Çalıştırma ortamı

Doğrulanan dağıtım hedefi 64 bit Windows işletim sistemidir. Çıktı, çalışma zamanını içermeyen win-x64 paketidir. Bu nedenle hedef makinede .NET 10 Windows Desktop Runtime bulunmalıdır. Uygulamanın yerel veri dizininde yazma iznine ihtiyacı vardır. Ayrı bir veritabanı sunucusu kurulmaz.

### 4.2. Geliştirme ortamı

Ders yönergesinde Visual Studio 2026 ve C# belirtilmiştir [1]. Çözümün IDE üzerinden açılması için .NET masaüstü geliştirme iş yükü ve .NET 10 hedefini destekleyen SDK gereklidir. DevExpress paketlerine erişim sağlanmalı, kullanım hakkı veya deneme süresi kontrol edilmelidir. Rapordaki derleme sonuçları komut satırından alınmıştır.

### 4.3. İsteğe bağlı bağlantılar

Yerel model kullanımı için Ollama hizmeti ve makineye kurulmuş bir model gerekir. Gösterimde qwen2.5:1.5b kullanılmıştır. Bulut seçeneği için ağ bağlantısı, kullanıcıya ait bir API anahtarı ve gönderim onayı gerekir. Klasör taraması ve Git bilgisi, elle oluşturulan projeler için ön koşul değildir.

## 5. Yazılım Mimarisi

Uygulama dört katmana ayrılmıştır. Bir kullanıcı işlemi arayüzde başlar. Uygulama hizmeti ilgili kayıtları getirir, alan nesnesinden geçişi doğrulamasını ister ve sonucu depo arayüzü üzerinden saklar.

![Şekil 1](report-assets/layers.png)

**Şekil 1.** Katmanların sorumlulukları ve bağımlılıkların yönü.

### 5.1. Bir görev hareketinin izlediği yol

Kullanıcı Kanban kartını taşıdığında MainForm, proje kimliğini, görev kimliğini, okunan revizyonu ve hedef sütunu PlanningWorkspaceService.MoveTaskAsync metoduna iletir. Proje kapsamı ve kayıt durumu denetlendikten sonra ProjectTask.Move çağrılır. Geçiş kabul edilirse değişiklik kalıcı hâle getirilir.

Taşıma işleminin reddedilebilmesi önemlidir. Bir kartın görsel olarak başka bir sütuna sürüklenmesi, tamamlanma koşullarını geçersiz kılmaz. Kullanıcıya gösterilen sonuç, alan kuralının izin verdiği durumdur [3, 4].

### 5.2. Bağımlılıkların kurulması

DesktopServices, hizmetleri SQLite depoları ve model sağlayıcılarıyla bir araya getirir. Örneğin ProjectWorkspaceService bir IProjectRepository alır. SQLite sorguları bu arayüzü gerçekleştiren SqliteProjectRepository içinde kalır. Böylece formun tablo adlarını veya bağlantı ayrıntılarını bilmesine gerek kalmaz.

## 6. Nesne Tabanlı Programlama İlkeleri

Sınıf tasarımında proje, görev ve karar gibi iş kavramları ile bu kayıtları saklayan veya yorumlayan bileşenler ayrılmıştır. Şekil 2, arayüz kalıtımı, veri erişimi ve yapay zekâ sağlayıcısı seçimine ilişkin üç örneği aynı diyagramda gösterir.

![Şekil 2](report-assets/uml.png)

**Şekil 2.** Seçilmiş sınıflar ve arayüzler. Üyelerin yalnızca konuyla ilgili bölümü gösterilmiştir.

Boş üçgenli düz çizgi kalıtımı, boş üçgenli kesikli çizgi arayüz gerçekleştirimini gösterir. Dolu oklar kullanım yönünü belirtir. Artı işareti herkese açık, eksi işareti sınıfa özel üyeleri gösterir. Üç nokta, kısaltılmış parametre listesidir.

### 6.1. Kalıtım ve soyutlama

MainForm, DevExpress.XtraEditors.XtraForm sınıfından türetilmiştir. Form, pencere davranışını ve görünüm desteğini devralır. ProcessCmdKey metodunu geçersiz kılarak Ctrl+B ile menüyü açıp kapatır. Kendisine ait olmayan tuşları temel sınıfa iletir.

IProjectRepository, verinin nerede saklandığını kullanım senaryosundan soyutlar. Uygulama katmanı, kayıt getirmek için GetAsync çağrısına ihtiyaç duyar. Sorgunun EF Core ile kurulması ve veritabanı bağlamının ömrü altyapı katmanının sorumluluğundadır.

## 6.2. Kapsülleme ve Durum Geçişleri

SoftwareProject sınıfında ad ve yaşam döngüsü dışarıdan okunabilir. Değişiklikler ise sınıfın izin verdiği metotlardan geçer. Aşağıdaki özellikler SoftwareProject.cs dosyasından alınmıştır.

```csharp
public string Name { get; private set; }
public ProjectLifecycle Lifecycle { get; private set; }
```

Bir proje adı UpdateDetails aracılığıyla değiştirilir. Arşivlenmiş bir projenin yeniden kullanılabilmesi için Restore çağrılır. Proje bu işlemden sonra OnHold durumuna geçer. Böylece bir kullanıcının yeniden açtığı işin otomatik olarak yürütülüyor kabul edilmesi önlenir.

## 6.3. Arayüzler ve Çok Biçimlilik

IAiPromptEnhancer aşağıdaki işlemi tanımlar. Çağıran kod sağlayıcının somut türünden bağımsız olarak aynı istek ve sonuç tiplerini kullanır.

```csharp
Task<AiPromptEnhancementResult> EnhanceAsync(
    AiPromptEnhancementRequest request,
    CancellationToken cancellationToken = default);
```

OllamaPromptEnhancer yerel hizmete, OpenAiPromptEnhancer bulut hizmetine erişir. ProjectAssistant.AskAsync, kendisine verilen sağlayıcının EnhanceAsync metodunu çağırır. Hangi gerçekleştirimin çalışacağı çalışma anında belirlenir. Aynı sözleşme, testlerde bağlantı hatasının gerçek bir bulut isteği göndermeden sınanabilmesini sağlar.

## 6.4. Koleksiyonlar ve Genel Türler

MainForm.Assistant.cs içindeki aşağıdaki alan her projenin oturum geçmişini ayrı bir listeye bağlar. Guid anahtarı proje kimliğidir. Listeye yalnızca AssistantTurn türündeki konuşma kayıtları eklenebilir.

```csharp
private readonly Dictionary<Guid, List<AssistantTurn>> assistantHistory = new();
```

IReadOnlyList<ProjectRecord> ise listeleme işleminin sonucunu salt okunur bir koleksiyon sözleşmesiyle döndürür. Arayüz, çağıranın sonuç listesine doğrudan ekleme yapmasını engeller.

## 6.5. İstisna Yönetimi

Kullanıcı iptali ile sağlayıcı zaman aşımı ayrı işlenir. Aşağıdaki koşul, kullanıcının iptal etmediği bir istekte sağlayıcının bekleme süresinin dolduğunu ayırt eder.

```csharp
catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
```

Kullanıcı isteği durdurduğunda işlem iptal edilir. Zaman aşımı durumunda kullanıcıya yeniden deneme veya daha küçük bir model seçme olanağı sunulur. Başarısız istek sonucunda yapay bir yanıt üretilmez.

## 7. Veritabanı Tasarımı

SQLite şemasında on uygulama tablosu vardır. Şekil 3, gösterim veritabanındaki birincil ve yabancı anahtar tanımlarından hazırlanmıştır. EF Core geçiş geçmişi ve SQLite iç tabloları diyagrama alınmamıştır [5].

![Şekil 3](report-assets/er.png)

**Şekil 3.** Varlık-ilişki diyagramı. Sadeleştirilmiş alan adları gerçek tablolardaki adlarla eşleşir.

Merkezdeki projects kaydına bağlı her alt kayıt tek bir projeye aittir. Proje başına en fazla bir geliştirme evresi kaydı bulunabilir. Görevler bir kilometre taşına bağlanmadan da saklanabilir. Bir kanıtın görevle ilişkilendirilmesi de isteğe bağlıdır.

task_dependencies tablosunda TaskId bağımlı görevi, PrerequisiteId ön koşul olan görevi gösterir. İki yabancı anahtarın her birinde ProjectId de yer alır. Bu yapı aynı projedeki görevler arasında çoktan çoğa ilişki kurar.

## 7.1. Kalıcılık ve Veri Bütünlüğü

### Şema geçişleri

LocalDatabase.InitializeAsync açılışta veritabanını denetler. EF Core, uygulanmış geçişleri __EFMigrationsHistory tablosundan izler. Sınanan temiz profilde 11 geçiş bulunmuştur. Mevcut bir veritabanında bekleyen geçiş varsa güncelleme öncesinde çevrim içi SQLite yedeği alınır. Yedekleme başarısız olursa geçiş uygulanmaz.

### Ekleme, sorgulama, güncelleme ve silme

İşlem | Kampüs Kütüphanesi örneği
--- | ---
Ekleme | Kullanıcı, Ödünç işlemleri kilometre taşına Barkod testi görevini ekler.
Okuma | Etkin projenin görevleri listelenir. Durum, öncelik ve kilometre taşı üzerinden süzülebilir.
Güncelleme | Görev engellendiğinde gerekçe ve yeni durum, okunan revizyon denetlenerek kaydedilir.
Silme ve geri alma | Arşivleme, kaydı olağan görünümden çıkarır. Görev ve bilgi kayıtları gerektiğinde geri yüklenebilir.

### İlişkisel sınırlar ve uygulama kuralları

projects.SetupJson sihirbaz bilgilerini, tasks.PlanJson alt görevler ve tahminler gibi planlama ayrıntılarını taşır. knowledge ve decisions tablolarındaki MemoryJson alanları bellek üst verisini saklar. Bir sorunun çözüm bağlantısı bu üst veride yer alır. Bağlantının aynı projeye ait olması uygulama katmanında doğrulanır. Bu bağlantı ER diyagramında ayrı bir yabancı anahtar olarak gösterilmemiştir.

Birincil ve yabancı anahtarlar, döngüsel bağımlılık gibi tüm iş kuralı ihlallerini tek başına önleyemez. Görev hizmeti yeni bağımlılık eklenirken döngü oluşup oluşmayacağını denetler. Revision değeri değişmiş bir kaydın eski kopyayla güncellenmesi reddedilir.

### Yedekleme ve geri yükleme

SQLite çevrim içi yedekleme işlemi, WAL dosyasındaki kalıcılaşmış değişiklikleri de kapsar. Geri yüklemede kaynak dosyanın bütünlüğü ve şema geçmişi denetlenir, etkin veritabanının güvenlik kopyası alınır. Çakışan bir dosya kilidi varsa kullanıcıya diğer pencereleri kapatması bildirilir.

## 8. Uygulama Modülleri

### 8.1. Proje sihirbazı ve proje ayrıntıları

Gösterimde, bir kütüphanenin ödünç ve iade işlemleri için geliştirilen yazılım projesi izlenmiştir. Veriler yalnızca bu gösterim için oluşturulmuştur. Uygulamanın İngilizce arayüzü korunmuş, proje kayıtları Türkçe girilmiştir.

![Şekil 4](report-assets/wizard.png)

**Şekil 4.** Beş adımlı sihirbazın ilk adımı. Kayıt yeniden açıldığında amaç, tür ve tarihler korunur.

![Şekil 5](report-assets/details.png)

**Şekil 5.** Workspace içindeki Project Details sekmesi. Sihirbazda girilen bilgiler klasör taraması gerektirmeden okunabilir.

## 8.2. Genel Bakış ve Görev Listesi

![Şekil 6](report-assets/dashboard.png)

**Şekil 6.** Dashboard. Beş görevin biri bitmiştir. Bir gecikme, bir engel ve bir açık sorun sağlık puanını etkiler.

![Şekil 7](report-assets/tasks.png)

**Şekil 7.** Task list. Tarih, öncelik, durum ve alt görev bilgileri aynı satırda incelenebilir. Geciken Barkod testi renkli satırla belirtilmiştir.

## 8.3. Kanban ve Kilometre Taşları

![Şekil 8](report-assets/kanban.png)

**Şekil 8.** Kanban görünümü. İade kontrolünün iki alt adımından biri tamamlanmıştır. Barkod testi engellenmiş durumdadır.

![Şekil 9](report-assets/milestones.png)

**Şekil 9.** Milestones görünümü. Ödünç işlemlerinde üç görevden biri tamamlanmıştır. Pilot sürümün iki görevi henüz açıktır.

## 8.4. Proje Belleği ve Zaman Çizelgesi

![Şekil 10](report-assets/memory.png)

**Şekil 10.** Memory Center. Sabitlenmiş okuyucu sorunu, ilgili görev ve kilometre taşıyla birlikte kaydedilmiştir. KTP-42 destek kaydının kodudur.

![Şekil 11](report-assets/timeline.png)

**Şekil 11.** Evidence & Timeline. Bellek girdileri, teknik kararlar ve bağımlılık değişiklikleri zaman sırasına göre izlenebilir.

## 8.5. Proje Analizi

![Şekil 12](report-assets/analyzer.png)

**Şekil 12.** Project Analyzer. Tamamlanma oranı, sağlık puanı ve önerilen işlemler aynı veri kümesinden hesaplanır [4].

### Puanın yeniden hesaplanması

İlerleme, tamamlanmış veya doğrulanmış görevlerin toplam görevlere oranıdır. Örnekte 1 / 5 = %20 bulunur. Sağlık puanı ise 100’den aşağıdaki kesintilerin çıkarılmasıyla elde edilir. Her satırın üst sınırı ayrı uygulanır. Sonuç sıfırın altına düşmez.

Kesinti nedeni | Birim / üst sınır | Örnekte
--- | --- | ---
Gecikmiş görev | 8 / 32 | 8
Engellenmiş görev | 10 / 30 | 10
Gecikmiş kilometre taşı | 8 / 16 | 0
Kritik açık sorun | 25 / 50 | 0
Diğer açık sorun | 4 / 12 | 4
Proje bitiş tarihinin aşılması | 15 / 15 | 0
En az 14 günlük hareketsizlik | 10 / 10 | 0

Barkod testi hem gecikmiş hem engellenmiştir. Okuyucu sorunu yüksek önemlidir, kritik değildir. Sonuç 100 − 8 − 10 − 4 = 78’dir. Risk aralıkları 80–100 düşük, 60–79 orta, 40–59 yüksek ve 0–39 kritiktir. Bu hesapta dil modeli kullanılmaz.

## 9. Yapay Zekâ Entegrasyonu

### 9.1. Proje bağlamının hazırlanması

ProjectAssistant, seçili projenin kurulum bilgilerini, görevlerini, kilometre taşlarını, kararlarını ve analiz sonuçlarını bir araya getirir. Soruya uygun kayıtlar, seçili görevle bağlantılar, sabitlenmiş girdiler ve güncellik dikkate alınır. Proje bağlamı 8.000 karakterle sınırlandırılır. Takip sorularında aynı projenin son iki konuşma turu kullanılabilir.

![Şekil 13](report-assets/ai.png)

**Şekil 13.** AI Assistant üzerinden gerçek yerel çıkarım. qwen2.5:1.5b modeli, barkod testi için sorulan destek kodunu KTP-42 olarak vermiştir.

### 9.2. Yanıtın doğrulanması

Şekil 13’teki soruda destek kodu belirtilmemiştir. Modelin verdiği kod, Şekil 10’daki sorun kaydı ve görevdeki engel açıklamasıyla karşılaştırılmıştır. Aynı kod iki kayıtta da bulunduğu için yanıtın tek başına hangi kayıttan üretildiği belirlenemez. Bu deneme, kayıtlı bir bilginin geri çağrılmasını sınar.

### 9.3. Kullanıcı denetimi

Yerel Ollama bağlantısı sınanabilir ve yüklü model seçilebilir. Bulut seçeneğinde gönderilecek içerik kullanıcıya gösterilir. Gizli bilgi olabilecek örüntülerin maskelenmesi insan denetiminin yerini tutmaz. Seçilen yanıt ancak kullanıcı onayından sonra doğrulanmamış yapay zekâ önerisi olarak belleğe kaydedilir.

## 9.4. İstem Hazırlama ve Raporlama

![Şekil 14](report-assets/prompt.png)

**Şekil 14.** Prompt Generator. Barkod testi seçildiğinde görev gerekçesi ve doğrulama hedefi düzenlenebilir Codex taslağına eklenir. İlk taslak çevrimdışı hazırlanır.

![Şekil 15](report-assets/reports.png)

**Şekil 15.** Reports & onboarding. Proje özeti gözden geçirildikten sonra PDF raporu veya veri aktarımı için JSON paketi oluşturulabilir.

## 10. Testler ve Doğrulama

### 10.1. Otomatik testlerin kapsamı

Release yapılandırmasında derleme sıfır hata ve sıfır uyarıyla sonuçlanmıştır. Çözümün test kayıtlarında aşağıdaki sonuçlar yer almaktadır [7]. Bunlar ilgili sürümün çalıştırma sonuçlarıdır. Her kullanıcı etkileşiminin ve her donanım birleşiminin sınandığı anlamına gelmez.

Test projesi | Başarılı | Başarısız | Atlanan
--- | --- | --- | ---
ProjectBrain.Tests | 224 | 0 | 0
ProjectBrain.Desktop.Tests | 10 | 0 | 0
Toplam | 234 | 0 | 0

### 10.2. Uçtan uca senaryo

UniversityDemoTests, ayrı bir geçici veritabanında proje oluşturma, düzenleme, arşivden geri alma, bağımlı görev, kabul edilmiş karar ve teslim özeti adımlarını birleştirmiştir. Bu testin İngilizce veri kümesinde yerel model LIB-42 kodunu döndürmüş, kullanıcı onayıyla kaydedilen yanıt geri yükleme sonrasında da okunmuştur. Türkçe ekran görüntülerindeki KTP-42 ayrı bir gösterim kaydıdır.

PDF çıktısından metin çıkarılarak proje adı ve görevler kontrol edilmiştir. Diğer projenin adı ve yedeklemeden sonra eklenip geri yüklemede kaldırılan görev metinde bulunmamıştır. Temiz profilde SQLite bütünlük denetimi başarılı olmuş, yabancı anahtar ihlali saptanmamıştır.

### 10.3. Olumsuz durumlar ve tekrarlanabilirlik

Çakışan revizyonlar, geçersiz durum geçişleri, bağımlılık döngüleri, arşivlenen kayıtlar ve proje sınırları ayrı testlerle ele alınmıştır. Sağlayıcı hatası, zaman aşımı ve kullanıcı iptali denetimli test yanıtlarıyla sınanmıştır. Canlı Ollama çağrıları bu benzetimlerden ayrı değerlendirilmiştir.

Yerel dağıtım için hazırlanan Windows x64 uygulaması geçici bir profilde iki kez başlatılmış ve düzgün kapatılmıştır. Biçim denetimi başarılıdır. Altı çözüm projesinin doğrudan ve dolaylı NuGet bağımlılıklarında tarama tarihinde bilinen bir güvenlik açığı bildirilmemiştir.

### 10.4. Analiz sınırları

Arşivlenmiş projelere puan verilmez. Görev, kilometre taşı, açık sorun ve değerlendirmeye uygun son tarih bulunmayan projeler de puanlanmaz. Tarih aşımı ve hareketsizlik kesintileri planlanan veya etkin projelerle sınırlıdır. Hareketsizlik için bekleyen iş de bulunmalıdır. Süresi tahmin edilmeyen görev sayısı, bilinen saat toplamından ayrı gösterilir.

## 11. Karşılaşılan Problemler ve Çözümleri

### 11.1. Eksik klasör bilgisi

Bir projeyi anlamak için yalnızca dosya taramasına dayanıldığında, henüz kodu yazılmamış gereksinimler ve yazılı olmayan kararlar kaybolabilir. Proje sihirbazının alanları, bellek kayıtları ve görevler bu bilgileri kullanıcıdan doğrudan alır. Klasör seçimi ek bir veri kaynağı olarak korunmuştur.

### 11.2. Eski veriyle güncelleme

Aynı kayıt iki farklı görünümde açıldığında bir görünümün eski değerleri diğerinin değişikliklerini ezebilir. Kayıt sürümü karşılaştırılır. Sürüm uyuşmadığında işlem reddedilir ve kullanıcının güncel kaydı yeniden incelemesi gerekir. Görev bağımlılıkları için ayrıca proje kimliği ve döngü denetimi yapılır.

### 11.3. SQLite dosya kilidi

Windows üzerinde başka bir dosya tanıtıcısı açıkken geri yükleme denenmiş ve dosya erişim hatası yeniden üretilmiştir. Çözümde yalnızca etkin veritabanının bağlantı havuzu temizlenir. Dosya değiştirilmeden önce özel erişim sınanır. Kilit bırakıldıktan sonra yeniden deneme testi başarılı olmuştur.

Önceden gözlenen aralıklı kilitlenmenin bu durumla aynı nedenden kaynaklandığı kesinleştirilememiştir. Erişim denetiminden sonra başka bir sürecin dosyayı açma olasılığı da vardır. Bu nedenle geri yüklemeden önce diğer uygulama örneklerinin kapatılması önerilir.

### 11.4. Yanıltıcı model çıktısı ve eski bağlam

Model erişilemediğinde çevrimdışı üretilen istem, model yanıtı olarak gösterilmez. Yanıt bir öneri olarak işaretlenir. Veritabanı geri yüklendiğinde eski oturum geçmişi ve istem seçimi temizlenir. Böylece geri alınmış bir değişikliğin yeni konuşmaya taşınması önlenir.

### 11.5. Ekran ölçekleme ve tercihler

Test penceresinin DPI ayarı uygulamayla eşleştirilmiş, dar kartlarda tarih biçimi kısaltılmış ve konuşma alanının iç boşlukları düzenlenmiştir. Tema değişikliği ilk durumda yalnızca açık oturumda geçerliydi. Tercihin profil dizinine yazılması ve form yeniden açıldığında okunması sağlanmıştır. Yeniden açılış davranışı masaüstü testinde doğrulanmıştır.

## 12. Kurulum ve Kullanım

### 12.1. İlk çalıştırma

Windows x64 dağıtım klasörü bütün olarak kopyalanır. .NET 10 Windows Desktop Runtime kurulduktan sonra ProjectBrain.Desktop.exe çalıştırılır. Varsayılan veritabanı aşağıdaki konumda oluşturulur. Şema geçişleri ilk açılışta otomatik uygulanır.

```text
%LOCALAPPDATA%\ProjectBrainLite\projectbrain.db
```

![Şekil 16](report-assets/settings.png)

**Şekil 16.** Backup & Settings. Gösterim için ayrılmış geçici veritabanı, yedekleme, geri yükleme ve yerel model seçimi.

### 12.2. Önerilen kullanım sırası

Projects bölümünde yeni bir proje açılır. İlk adımda yalnızca proje adı zorunludur. Diğer adımlarda teknoloji, kapsam ve mevcut durum kaydedilir. Son adımda bilgiler gözden geçirilir. Ctrl+L ile etkin proje değiştirilebilir.

Tasks bölümünde görevler ve kilometre taşları eklenir. Memory Center içinde sorun ve kararlar ilgili çalışmayla ilişkilendirilir. Analyzer bölümünde puan ve öneriler incelenir. F5 güncel kayıtları yeniden yükler.

Yerel yapay zekâ için Ollama çalıştırılır. AI Assistant ekranındaki Test connection ile kullanılabilen model seçilir. Soru Ctrl+Enter ile gönderilir. Rapor üretmek için Reports bölümündeki Export PDF report kullanılır. PDF, veritabanı yedeğinin yerine geçmez.

## 13. Sonuç ve Gelecek Çalışmalar

Kampüs Kütüphanesi örneğinde beş görevden birinin bitirilmiş olması tek başına hangi işin öncelikli olduğunu açıklamaz. Barkod testinin süresi geçmiş, okuyucunun bağlantı sorunu çözülmemiş ve kabul testi bu işe bağlanmıştır. Bu nedenle gecikmenin kaynağına ulaşmak için görev, sorun ve bağımlılık birlikte okunmalıdır.

Proje bu bilgiyi üç biçimde sunmaktadır. Kanban görünümü işin durumunu, analiz ekranı kayıtların puana etkisini, yerel asistan ise kullanıcı tarafından sorulan ayrıntıyı gösterir. KTP-42 kodunun doğrulanabilmesi, model yanıtını değerlendirmek için kaynak kayıtların erişilebilir olmasının önemini göstermiştir.

Denemeler tek bir Windows geliştirme ortamında yürütülmüştür. Fiziksel fareyle uçtan uca sürükleme, farklı DPI değerlerine sahip monitörler arasında taşıma, temiz bir bilgisayara kurulum ve gerçek bulut çağrısı ayrıca doğrulanmalıdır. Uzun süreli kaynak tüketimi için ölçüm yapılmamıştır.

Gelecek çalışmalarda farklı büyüklüklerdeki proje kümelerinde bağlam seçiminin doğruluğu ölçülebilir. Yanıtların kaynak kayıtlara uygunluğu, yanlış proje bilgisi içerip içermediği ve eksik veriyi açıkça belirtip belirtmediği ayrı ölçütler olarak ele alınabilir.

## 14. Yapay Zekâ Araçlarının Kullanımı

Bu çalışmanın geliştirilmesinde ve raporunun hazırlanmasında OpenAI ChatGPT ve Codex araçlarından yararlanılmıştır. Kullanım alanları gereksinimlerin çözümlenmesi, C# kodunun yazılması ve düzenlenmesi, hata araştırması, test senaryoları, ekran yakalama işlemlerinin otomasyonu, diyagramların hazırlanması ve Türkçe rapor metninin oluşturulmasıdır.

Uygulama içindeki yapay zekâ kullanımı geliştirme desteğinden bağımsızdır. Gösterim sırasında Ollama üzerinde qwen2.5:1.5b modeline gerçek bir soru gönderilmiştir. Ekran görüntüleri çalışan Release uygulamasından alınmıştır. Proje kayıtları örnek amaçlıdır ve gerçek kütüphane kullanıcılarına ait veri içermez.

Model çıktıları tek başına doğrulama kanıtı olarak değerlendirilmemiştir. Sağlık hesabı kaynak koddaki kurallarla, destek kodu kaydedilmiş sorunla, test sayıları ise Release çalıştırma günlüğüyle karşılaştırılmıştır.

## 15. GitHub Bağlantısı ve Kaynakça

### 15.1. Kaynak kodu

Projenin yerel Git yapılandırmasındaki origin uzak deposunun adresi aşağıdadır. Bu rapor yerel çalışma kopyasını esas alır. Son değişikliklerin uzak depoda bulunduğu ve öğretim elemanının erişim yetkisi bu çalışma kapsamında doğrulanmamıştır.

https://github.com/alaamadii/theProbrain

### 15.2. Birincil kaynaklar

[1] Nesne Tabanlı Programlama, 2. Sınıf Dersi Dönem Projesi Yönergesi. Ders kapsamında dağıtılan dört sayfalık proje föyü, the final project.pdf, özellikle bölümler 2, 3, 5, 6 ve 7.

[2] ProjectBrain Lite, PROJECT.md ve README.md. Geliştirme aşamaları, kurulum adımları ve doğrulama kapsamı.

[3] ProjectBrain.Domain, SoftwareProject.cs ve ProjectTask.cs. Proje yaşam döngüsü, görev geçişleri ve kapsülleme örnekleri.

[4] ProjectBrain.Application, ProjectAnalyzer.cs, ProjectAssistant.cs, PlanningWorkspaceService.cs ve AiPromptEnhancement.cs. Puanlama, bağlam seçimi, görev hareketleri ve sağlayıcı sözleşmesi.

[5] ProjectBrain.Infrastructure, ProjectBrainDbContext.cs, LocalDatabase.cs, LocalDatabaseRecoveryService.cs ve EF Core geçişleri. SQLite şeması, veri bütünlüğü ve geri yükleme kontrolleri.

[6] ProjectBrain.Desktop, DesktopServices.cs, MainForm.cs ve ilgili kısmi sınıflar. Sunum katmanı, ekran görüntüleri ve hizmet bağlantıları.

[7] ProjectBrain.Tests ve ProjectBrain.Desktop.Tests. Özellikle ProjectAnalyzerTests, DatabaseRecoveryTests, ProjectAssistantTests, UniversityDemoTests ve WinFormsSmokeTests. Release doğrulama çıktıları ve geçici profil üzerinden alınan ekran görüntüleri.

### 15.3. Doğrulama komutları

Aşağıdaki komutlar çözümün kök dizininde çalıştırılır. Paketlerin geri yüklenebilmesi için DevExpress paket kaynağına erişim gerekir. Canlı model kontrolleri için testten önce PROJECTBRAIN_LIVE_UI değişkeni 1 olarak ayarlanır.

```text
dotnet restore ProjectBrainLite.slnx
dotnet build ProjectBrainLite.slnx -c Release --no-restore
dotnet test ProjectBrainLite.slnx -c Release --no-build
```
