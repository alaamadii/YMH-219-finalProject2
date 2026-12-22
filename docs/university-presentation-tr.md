# ProjectBrain Lite
**YMH219 · Alaa K M Madi · 240541609**

## 1. Bir sonraki adım ne?

Kampüs Kütüphanesi projesinde barkod testi bekliyor. Testi kim, hangi gerekçeyle durdurdu? ProjectBrain Lite görevleri, kararları ve sorunları aynı proje içinde tutar. Çalışmaya dönen geliştirici engeli ve ilgili kararı birlikte inceleyebilir.

![Projenin genel görünümü](report-assets/dashboard.png)

## 2. Görevden karara

Önce bir kilometre taşı belirliyorum. Barkod testine bir ön koşul ekliyorum. Ön koşul tamamlanmadan ilerlemeyi denediğimde uygulama beni uyarıyor. **Memory Center** içinde sorunu ve çözüm kararını göreve bağlıyorum.

![Görev panosu](report-assets/kanban.png)

## 3. Mimari ve nesne tabanlı tasarım

DevExpress **GridControl** kayıtları gösterir. **MainForm**, **XtraForm** sınıfından türetilir. Application katmanı işlemi yönetir. Domain katmanındaki **SoftwareProject** özel ayarlayıcılar ve doğrulama metotlarıyla durumunu korur. Infrastructure kayıtları EF Core ile SQLite’a yazar.

![Katmanlar](report-assets/layers.png)

## 4. Veri bütünlüğü

Bir proje birden çok görev içerir. Yabancı anahtarlar ilişkileri korur. Görev bağımlılıkları ön koşulları gösterir. Revision değeri eski bir düzenlemenin yeni kaydı ezmesini önlemeye yardımcı olur. Arşivlenen kayıtlar geri alınabilir.

![Tablolar ve ilişkiler](report-assets/er.png)

## 5. Yapay zekâ nasıl kullanılıyor?

**Analyzer** riskleri sabit kurallarla hesaplar. **AI Assistant** seçilen proje bağlamını yerel Ollama modeline gönderir. Modelin verdiği destek kodunu görevdeki LIB-42 ile karşılaştırıyorum. Yanıtın belleğe kaydedilmesine kullanıcı karar verir. İstem geliştirmede **IAiPromptEnhancer** arayüzü farklı sağlayıcıların aynı sözleşmeyle çalışmasını sağlar.

![Yerel model ile soru ve yanıt](report-assets/ai.png)

## 6. Sonuç ve canlı gösterim

Görev, engel ve çözüm arasında izlenebilir bir bağlantı kurduk. Şimdi projeyi yeniden açıp kayıtların korunduğunu göstereceğim ve PDF çıktısını inceleyeceğim.

[Canlı gösterim adımları](university-demo-script-tr.md) · [Yazılı rapor](NTP-Rapor%20Dosyas%C4%B1.pdf)
