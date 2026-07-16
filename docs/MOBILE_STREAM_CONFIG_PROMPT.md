# Mobil taraf görevi — `stream_config` + çözünürlük sabitleme

> Bu dosya, **Mac'teki Claude'a verilecek prompt**tur. Windows tarafı bitti ve
> push edildi; mobil (Flutter) tarafta yapılacak iş burada.
> Değişiklik `lib/` altında **ortak Dart** olduğu için hem iOS hem Android'i düzeltir.

---

## PROMPT (Mac'teki Claude'a olduğu gibi ver)

PhoneCam projesinde çalışıyorsun (Flutter mobil istemci + Windows .NET host).
Repo: `https://github.com/cagribatuhansen/phonecam` — `master` dalını çek, en son
commit'i al (`git pull`). Mobil uygulama `apps/mobile`.

**Bağlam / mevcut durum**
- iPhone → Windows WebRTC akışı **çalışıyor** (host frame alıyor, sanal kameraya
  basıyor). Windows tarafında görüntü formatı ve letterbox hataları düzeltildi.
- Windows masaüstü uygulamasına **çözünürlük/FPS seçici** eklendi (480p/720p/1080p/
  1440p/4K × 30/60). Seçim değişince host, telefona şu signaling mesajını gönderiyor:

```json
{
  "protocolVersion": 1,
  "messageType": "stream_config",
  "deviceId": "...",
  "payload": { "width": 1920, "height": 1080, "fps": 60, "codec": "VP8" }
}
```

- **Mobil uygulama bu mesajı şu an İŞLEMİYOR.** `webrtc_sender.dart` içindeki
  `handleRemote` sadece `answer` ve `ice_candidate` ile ilgileniyor; `stream_config`
  sessizce düşüyor.

**Asıl problem (önemli):**
Telefon, host'a **180x320**'ye kadar düşen çözünürlükler gönderdi. Bunun sebebi
kullanıcı ayarı değil, **WebRTC'nin otomatik kalite adaptasyonu** (bant genişliği/CPU
kısıtında libwebrtc çözünürlüğü kendiliğinden düşürür). Yani sadece `getUserMedia`
constraint'ini değiştirmek yetmez — adaptasyonu da yönetmen gerekir.

**Yapılacaklar**

1. `lib/webrtc/webrtc_sender.dart` → `handleRemote` içine `MessageType.streamConfig`
   case'i ekle: payload'dan `width`/`height`/`fps` oku ve akışı bu değerlere geçir.

2. Çözünürlüğü gerçekten uygula. İki yol var, ikisini de değerlendir:
   - Kamerayı yeni `VideoConfig` ile yeniden başlat (`MediaSource.stop()` →
     yeni constraint ile `start()`), yeni video track'i `RTCRtpSender.replaceTrack()`
     ile mevcut peer connection'a tak (renegotiation olmadan). Peer connection'ı
     baştan kurma — bağlantı kopar.
   - Ya da mümkünse `applyConstraints` kullan.

3. **Adaptif düşmeyi engelle** (asıl 180x320 sebebi):
   - `RTCRtpSender.parameters` üzerinden `degradationPreference` =
     `maintain-resolution` yap (çözünürlük yerine FPS düşsün).
   - `encodings` içinde `maxBitrate`/`minBitrate` ve `scaleResolutionDownBy = 1.0`
     ayarla ki libwebrtc kendiliğinden küçültmesin. LAN'da bant genişliği bol,
     1080p60 için ~8-12 Mbps, 4K60 için ~25-40 Mbps makul üst sınırlar.
   - Bunlar `flutter_webrtc`'de `sender.setParameters(...)` ile yapılır.

4. Mimariyi koru:
   - `MediaSource` / `IceConfiguration` / `PlatformEnvironment` soyutlamalarını bozma.
   - `CameraMediaSource` gerçek kamerayı, `SimulatorTestMediaSource` test görüntüsünü
     sağlıyor. `stream_config` ikisinde de anlamlı olmalı (test kaynağında sadece
     `VideoConfig` güncellensin).
   - **Android'i bozma** — aynı ortak kod Android'de de çalışıyor.

5. Cihaz limitleri:
   - Her iPhone 4K60 veremez. `getUserMedia` isteneni veremezse **en yakın desteklenen
     moda düş**, çökme. Gerçekte elde edilen çözünürlüğü UI'da göster.
   - Windows host zaten gelen her çözünürlüğü kendi formatına letterbox'lıyor, yani
     telefon daha düşük gönderse de görüntü bozulmaz.

6. Testler (`flutter test` geçmeli):
   - `stream_config` mesajının parse edilip `VideoConfig`'e dönüştüğü test
   - geçersiz/eksik payload'da çökmeme
   - `SimulatorTestMediaSource`'un yeni çözünürlük/FPS ile frame üretmesi
   - mevcut 28 testin hâlâ geçmesi

7. Doğrulama (Mac'te):
   - `flutter analyze` hatasız, `flutter test` geçer
   - iPhone'da: Windows uygulamasından 1080p30 seç → host log'unda
     `RECEIVED ... (1920x1080)` görünmeli (ya da cihazın verebildiği en yakın mod)
   - Android regresyonu: `flutter build apk --debug` başarılı

**Kurallar**
- Mevcut protokolü değiştirme (mesaj tipleri/şemalar Windows ile paylaşılıyor:
  `shared/schemas`, `docs/PROTOCOL.md`).
- Windows tarafına dokunma; sadece `apps/mobile`.
- Gerçekten çalıştırmadığın şeyi "doğrulandı" gösterme.
- İş bitince mantıklı commit(ler) at ve `master`'a push et.

---

## Windows tarafında hazır olanlar (Mac'in bilmesi gereken)

- Host, quality seçilince `stream_config` gönderiyor:
  `apps/windows/PhoneCam.Desktop/MainWindow.xaml.cs` → `OnQualityChanged`
- Payload modeli: `apps/windows/PhoneCam.Core/Protocol/Payloads.cs` →
  `StreamConfigPayload` (`width`, `height`, `fps`, `codec`, `camera`, `audioEnabled`,
  `mirror`, `rotationDegrees`)
- Host gelen frame'i her hâlükârda kendi sabit formatına letterbox'lar:
  `PhoneCam.VirtualCamera/Nv12.cs` → `ComposeLetterboxedFromBgr24`
- Host log'u alınan gerçek çözünürlüğü yazar:
  `[webrtc] RECEIVED N video frames from phone (WxH) -> virtual camera`
  → mobil değişikliğin işe yarayıp yaramadığını buradan doğrula.
