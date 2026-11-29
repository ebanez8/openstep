# FrameByStep

<img src="img/FrameByStep.png" width="64" height="64" alt="FrameByStep logosu" />

**Windows’ta iş akışınızı kaydedin, adımları düzenleyin ve tek bir HTML dosyasıyla paylaşın.**

FrameByStep, ekran görüntüleri ve tıklamalarla adım adım rehber hazırlayan açık kaynaklı bir Windows uygulamasıdır. Paylaştığınız rehber Edge veya Chrome’da çevrimdışı açılır.

[**Windows için indir**](https://github.com/aydncskn/openstep/releases/latest) · [Sürüm notları](docs/releases/v1.2.0.md) · [Hata bildir](https://github.com/aydncskn/openstep/issues)

<p align="center">
  <a href="img/current/html-guide.png"><img src="img/current/html-guide.png" alt="OpenSteps HTML rehberinde adım listesi, Not Defteri’ndeki örnek iş akışı ve gezinme düğmeleri" /></a>
</p>

[HTML görüntüleyicisini tam boy aç](img/current/html-guide.png)

**Not Defteri’ndeki örnek iş akışı**

1. Kaydı başlatın.
2. Adımları düzenleyin.
3. Rehberi HTML olarak paylaşın.

> [!NOTE]
> Arayüz varsayılan olarak Windows’un görüntüleme dilini izler. Kayıt çubuğunda veya rehber düzenleyicisinde **Ayarlar → Uygulama dili** bölümünden **Sistem dili**, **Türkçe** veya **English** seçebilirsiniz. HTML rehberi, dışa aktarma sırasında seçili olan dili kullanır.

## İndir ve çalıştır

1. [Son sürümün](https://github.com/aydncskn/openstep/releases/latest) **Assets** bölümünden `FrameByStep-v1.2.0-win-x64.exe` dosyasını indirin.
2. İndirdiğiniz dosyayı çalıştırın. Uygulama taşınabilirdir ve doğrudan EXE dosyasından başlatılır.
3. ZIP paketini tercih ederseniz çıkarıp içindeki `FrameByStep.exe` dosyasını çalıştırın.

**Desteklenen işletim sistemi** Windows 11 x64. Taşınabilir paket .NET 10 çalışma zamanını içerir. Uygulama imzasız olduğu için Windows SmartScreen ilk açılışta uyarı gösterebilir. İndirdiğiniz EXE veya ZIP dosyasının SHA‑256 değerini aynı adlı `.sha256` dosyasıyla karşılaştırabilirsiniz.

## Nasıl kullanılır?

### 1. İş akışını kaydedin

Kayıt çubuğunda **Yakalama** menüsünden **Etkin Ekran**, **Tüm Masaüstü** veya **Etkin Pencere** seçin. Varsayılan **Etkin Ekran**, tıkladığınız ekranı yakalar. **Kaydı başlat** düğmesine basın ve belgelemek istediğiniz işlemleri yapın.

<p align="center">
  <a href="img/current/recorder.png"><img src="img/current/recorder.png" alt="OpenSteps kayıt çubuğunda Etkin Pencere modu ve kaydı başlatma düğmesi" /></a>
</p>

Kayıt sırasında alt çubuk gizlenir. Ekranın üstündeki yüzen kontrol adım sayısını ve **Kaydı Durdur** düğmesini gösterir. FrameByStep sol, sağ ve çift tıklamaları ekran görüntüsü, tıklama işareti ve uygulamanın sağladığı arayüz bilgileriyle kaydeder. FrameByStep’in kendi arayüzüne, görev çubuğuna ve sistem tepsisine yapılan tıklamalar filtrelenir.

### 2. Kaydedin veya düzenleyin

**Kaydı Durdur** düğmesi HTML kaydetme penceresini açar. Bu pencereyi iptal etseniz de oturum bilgisayarınızda kalır. Önceki oturumu düzenlemek için kayıt çubuğundaki **Kayıtlı rehberler** düğmesini kullanın. Açık rehbere kayıt eklemek için düzenleyicide **Daha fazla adım kaydet** düğmesine basın.

<p align="center">
  <a href="img/current/editor.png"><img src="img/current/editor.png" alt="OpenSteps rehber düzenleyicisinde adım başlıkları, açıklamalar, ekran görüntüleri ve Rehberi dışa aktar düğmesi" /></a>
</p>

Düzenleyicide şunları yapabilirsiniz:

- Rehberin ve adımların başlıklarını, adım açıklamalarını değiştirin.
- Adımları yeniden sıralayın, silin veya elle yeni adım ekleyin.
- Ekran görüntülerini kırpın ve hassas alanları gizleyin.
- Dikdörtgen, ok, yarı saydam vurgu ve sıralı sayı/harf işaretleri ekleyin.
- Yanlış yakalanan bir görüntüyü dosyadan içe aktararak veya panodan yapıştırarak değiştirin.

FrameByStep görsel düzenlemelerini yeni bir PNG kopyasına kaydeder. Düzenlenmiş rehberi **Rehberi dışa aktar** ile tekrar HTML olarak kaydedebilirsiniz.

### 3. Tek dosyayla paylaşın

Kaydettiğiniz `.html` dosyası ekran görüntülerini, açıklamaları ve görüntüleyiciyi birlikte içerir. Ayrı bir görsel klasörü veya FrameByStep kurulumu gerektirmez.

| HTML görüntüleyicisinde | Kullanım |
| --- | --- |
| Adım listesi ve küçük önizlemeler | İstediğiniz adıma doğrudan geçin; listeyi gizleyip açın. |
| Önceki / Sonraki | Düğmelerle veya klavyenin `←` / `→` tuşlarıyla ilerleyin. |
| İlk / son adım | `Home` / `End` tuşlarını kullanın. |
| Yakınlaştırma ve sığdırma | Görüntünün ayrıntılarını inceleyin, ardından ekrana sığdırın. |
| Tam ekran ve slayt gösterisi | Rehberi sunum şeklinde, adımları elle ilerleterek gösterin. |

## Yerel kayıt ve gizlilik

FrameByStep hesap gerektirmez, ekran görüntülerini sunucuya yüklemez ve telemetri içermez. Oturumlar şu klasörde tutulur:

```text
%LOCALAPPDATA%\OpenSteps\Sessions
```

Her oturumda bir `session.json` dosyası ve ekran görüntüleri bulunur. **Kayıtlı rehberler** üzerinden oturumları yeniden açabilir, düzenleyebilir, silebilir ve tekrar dışa aktarabilirsiniz.

Etkin pencere yakalanamazsa uygulama tüm masaüstü görüntüsüne geri dönebilir. Ekran görüntüleri ve pencere/arayüz bilgileri özel veriler içerebilir; paylaşacağınız rehberi kontrol edin ve gerektiğinde kırpma veya gizleme araçlarını kullanın.

Yazı yazma eylemi algılanır, ancak yazılan karakterler saklanmaz. `Enter`, `Tab` ve `Ctrl+S` gibi tuşlar veya kısayollar adım olarak kaydedilebilir. Yazdığınız metin yine de ekran görüntüsünde görünebilir.

## Bilinen sınırlar

- Yönetici olarak çalışan uygulamalar, FrameByStep aynı yetkiyle çalışmıyorsa yakalama veya arayüz bilgilerine erişimi engelleyebilir.
- Bazı uygulamalar yeterli arayüz bilgisi sağlamaz; otomatik adım başlıklarını düzenlemek gerekebilir.
- Etkin pencerenin sınırları, tam ekran uygulamalar ve korumalı içerik ekran yakalamayı etkileyebilir.
- Masaüstü uygulamasının mevcut dışa aktarma akışı tek dosyalık HTML üretir.

## Kaynaktan derleme

Windows üzerinde [global.json](global.json) dosyasında belirtilen **.NET 10 SDK** sürümü gereklidir. Proje C# ve WPF ile geliştirilir.

```powershell
dotnet build OpenSteps.sln
dotnet run --project src\OpenSteps.App\OpenSteps.App.csproj
```

Testleri çalıştırmak için:

```powershell
dotnet test OpenSteps.sln
```

Depoda `OpenSteps.App` masaüstü arayüzünü, `OpenSteps.Capture` Windows yakalama katmanını, `OpenSteps.Core` oturum ve dışa aktarma işlemlerini içerir. Katkı yapmadan önce [AGENTS.md](AGENTS.md) kurallarını ve arayüz/yakalama değişiklikleri için [elle doğrulama adımlarını](docs/manual-smoke-test.md) inceleyin.

## Projenin kökeni ve lisans

FrameByStep, daha önce OpenSteps adıyla yayımlandı. Bu depo, [ebanez8/openstep](https://github.com/ebanez8/openstep) projesinden çatallanmıştır. Tek dosyalık etkileşimli HTML rehberi, Türkçe görüntüleyici kontrolleri ve yüzen kayıt kontrolü bu çatalda geliştirilmiştir. Örnek ekran görüntüleri önceki OpenSteps v1.1.1 sürümünden alınmıştır.

MIT lisansı ile dağıtılır. Kaynak projenin ve katkı sahiplerinin lisans bildirimi [LICENSE](LICENSE) dosyasında korunur.
