# ProjectBrain Lite — Canlı gösterim

## Hazırlık

[Kurulum adımlarını](../README.md) tamamlayın. Ollama hizmetini açın ve `ollama list` çıktısında `qwen2.5:1.5b` modelini kontrol edin. Sunumdan önce aynı bilgisayarda bağlantıyı ve ekran ölçeğini deneyin. Yayımlanan uygulamanın klasöründe PowerShell açın. Aynı oturumda yeniden açmak için yalnızca son satırı tekrarlayın.

```powershell
$id = [Guid]::NewGuid().ToString('N')
.\ProjectBrain.Desktop.exe --qa-profile $id
```

## Gösterim akışı

1. **Projects → Create project** ile boş ad deneyin ve uyarıyı gösterin. Ardından “Kampüs Kütüphanesi” projesini kaydedin.
2. **Milestones** içinde “İlk sürüm” oluşturun. **Tasks** içinde “Okuyucu kurulumu” ve “Barkod testi” görevlerini ekleyin. Test açıklamasına “Destek kodu LIB-42” yazın. Kurulumu testin ön koşulu yapın.
3. **Kanban** üzerinde testi başlatmayı deneyin. Uyarıyı açıklayın. Kurulumu tamamlayın ve testi yeniden başlatın. Tamamlama ile doğrulama arasındaki farkı gösterin.
4. **Memory Center** içinde “Okuyucu bağlantısı kesiliyor” sorununu ve “Kablo değiştirilecek” kararını kaydedin. Görev bağlantısını, **Timeline** kaydını ve **Analyzer** önerisinin gerekçesini gösterin.
5. **AI Assistant → Test connection** ile Ollama bağlantısını sınayın. Yerel modeli seçip “Barkod testi için destek kodu nedir?” diye sorun. Yanıtı kaynak görevle karşılaştırın. Hatalı yanıtı kaydetmeyin. Bağlantı kurulamazsa hizmeti ve modeli kontrol edip tekrar deneyin. Çevrimdışı istem taslağı tek başına model gösterimini karşılamaz.
6. Geçici bir görev ekleyin, adını değiştirin, arşivleyin ve geri alın. İkinci bir proje açın. **Ctrl+L** ile projeler arasında geçip görevlerin ayrıldığını gösterin.
7. Uygulamayı kapatıp aynı kimlikle açın. İlk projede görevleri kontrol edin. **Reports → Export PDF report** ile çıktı alın ve görevlerin yer aldığını gösterin.
8. [Sunumdaki](university-presentation-tr.md) katman ve ER şemalarını açın. Bir görev kaydının arayüzden SQLite’a gidişini, kapsüllemeyi ve sağlayıcı arayüzünü açıklayın.
