# KadroGol

Türkçe halı saha maçı bulma, oyuncu eşleştirme ve saha yönetimi uygulaması.

## Mevcut kurulumdan geçiş

Çözümü `KadroGol.sln` ile açın. API için `UserSecretsId` değeri `KadroGol-Local-Development` olarak ayarlandı. Önceki kurulumdan geçerken yerel gizli ayarları bu kimliğe taşıyın ve JWT değerlerini aşağıdaki örneğe göre güncelleyin.
Mevcut veritabanınıza bağlanmak için bağlantı dizesini koruyun.
Aşağıdaki `Database=KadroGol` örneği yeni kurulumlar içindir.
Tarayıcıdaki oturum anahtarları değiştiği için ilk açılışta yeniden giriş yapın.
SQL Server testleri için bağlantı dizesini `KADROGOL_TEST_SQLSERVER` ile sağlayın.

## Teknoloji seçimi

`KadroGol.sln` içindeki uygulama ve test projeleri .NET 8 hedefler. `global.json`, 10.0.400 SDK bandındaki en yeni yüklü yamayı seçer. ASP.NET Core 8 çalışma zamanı ayrıca kurulur.

[Sakai React](https://github.com/primefaces/sakai-react) şablonunun üst çubuğu, rol menüsü, mobil gezintisi, alt bilgisi, ayar paneli ve Sass stilleri Vite ve React Router ile bütünleştirildi. Kaynak sürümü `cef0db541432b7fad962a72e7ee2fbbb187500dd`. Lisans `frontend/SAKAI-LICENSE.md` içinde. Tablolar, bildirimler, yıldızlar ve grafikler PrimeReact, günlük ve haftalık rezervasyonlar FullCalendar kullanır.

## Proje yapısı

- `backend/KadroGol.Core` alan varlıklarını ve depo arayüzünü içerir.
- `backend/KadroGol.DataAccess` EF Core bağlamını ve rezervasyon sorgularını içerir.
- `backend/KadroGol.Business` uygulama servislerini, EF sorgularını, maç kurallarını ve saha uygunluk denetimini içerir.
- `backend/KadroGol.Api` denetleyicileri, JWT politikalarını, AutoMapper eşlemelerini ve EF geçişlerini barındırır. Controller sınıfları istekleri servislere iletir ve servis sonuçlarını HTTP yanıtlarına dönüştürür.
- `frontend`: React + TypeScript + Vite, PrimeReact, merkezi Axios ve Auth Context.
- `backend/KadroGol.Tests`: Alan kuralları ve API entegrasyon testleri.
- `frontend/public/logo.png`: Uygulamanın resmi PNG logosu; menü, giriş/kayıt ekranı ve favicon’da kullanılır.

## Gereksinimler

- .NET SDK 10.0.400 veya aynı banttaki daha yeni yama ve ASP.NET Core Runtime 8.0.x
- Node.js 22 veya uyumlu güncel LTS ve npm
- SQL Server 2022+ veya SQL Server container

## Yapılandırma

API sırlarını kaynak koduna eklemeyin. Local geliştirme için user-secrets kullanın:

```powershell
cd backend/KadroGol.Api
dotnet user-secrets set "ConnectionStrings:Default" "Server=localhost;Database=KadroGol;User Id=sa;Password=<güçlü-parola>;TrustServerCertificate=True"
dotnet user-secrets set "Jwt:Key" "<en-az-32-byte-rastgele-gizli-anahtar>"
dotnet user-secrets set "Jwt:Issuer" "KadroGol"
dotnet user-secrets set "Jwt:Audience" "KadroGol.Web"
```

Frontend için `frontend/.env.local` oluşturun:

```dotenv
VITE_API_URL=http://localhost:5000/api
```

Production’da connection string, JWT anahtarı, issuer/audience ve CORS origin değerlerini deployment secret/env yapılandırmasından sağlayın.

AutoMapper lisans anahtarınız varsa `AutoMapper__LicenseKey` ortam değişkenini ayarlayın. Üretime almadan önce lisans koşullarını kontrol edin.

## Masaüstünden başlatma

Windows’ta yapılandırılmış projeyi `node frontend/start-local.mjs` komutuyla veya masaüstündeki **KadroGol** kısayoluyla açabilirsiniz. SQL Server çalışıyor olmalıdır. Başlatıcı API’yi 5000, arayüzü 5173 portunda kontrol eder ve varsayılan tarayıcıyı açar. Başlattığı sunucuları kapatmak için terminalde Ctrl+C kullanın.

## Veritabanı ve çalıştırma

Depo kökünden çalıştırın. `PanelFeatures` geçişi skor alanlarını ve saha görseli ile ret durumunu ekler. Görseller 2 MB ile sınırlıdır ve veritabanında veri URL’si olarak saklanır. İki skor da boş bırakılırsa geçmişte “Skor girilmedi” görünür.

```powershell
# Yalnızca kullanıcı dizinine kurulan yerel çalışma zamanı için
if (Test-Path "$env:LOCALAPPDATA/KadroGol/dotnet/dotnet.exe") {
  $env:DOTNET_ROOT_X64 = "$env:LOCALAPPDATA/KadroGol/dotnet"
}
dotnet tool restore
# ASP.NET Core 8 yalnızca kullanıcı dizinindeyse EF komutuna geçici sürüm seçimi uygula
if (Test-Path "$env:LOCALAPPDATA/KadroGol/dotnet/dotnet.exe") {
  $previousRollForward = $env:DOTNET_ROLL_FORWARD
  try {
    $env:DOTNET_ROLL_FORWARD = "Major"
    dotnet ef database update --project backend/KadroGol.Api
  } finally {
    $env:DOTNET_ROLL_FORWARD = $previousRollForward
  }
} else {
  dotnet ef database update --project backend/KadroGol.Api
}
dotnet run --project backend/KadroGol.Api --urls http://localhost:5000
```

Geliştirme ortamında Swagger `/swagger` altında açılır. İstemciyi ikinci terminalde çalıştırın:

```powershell
cd frontend
npm install
npm run dev
```

### Kayıt e-postası

Yerel geliştirmede doğrulama kapalıdır. Oyuncular ve işletmeler doğrudan kayıt olur.
Yeniden açmak için `backend/KadroGol.Api/appsettings.Development.json` dosyasında
`Mail:RequireVerification` değerini `true` yapıp API’yi yeniden başlatın.
Ayar belirtilmediğinde doğrulama açıktır. Arayüz bu ayarı `GET /api/auth/registration-options` ile okur.

Doğrulama açıkken oyuncu ve işletme kayıtlarında önce `POST /api/auth/verification-code` adresine
`{"email":"oyuncu@example.com"}` gönderin. Başarılı yanıt 204 döner.
`POST /api/auth/register` gövdesine aynı e-posta adresi ve altı rakamlı
`verificationCode` metnini ekleyin. Hesap ancak doğrulama sonrası oluşturulur.
Mevcut hesapların girişi değişmez.

Kod 10 dakika içinde bir kez kullanılabilir. Beş hatalı denemede geçersiz olur.
Aynı adres için 60 saniye sonra yeni kod istenebilir. Kodlar API belleğindedir.
API yeniden başlatılırsa yeni kod gerekir. Birden fazla API örneğine geçmeden
önce kodları ve deneme sayaçlarını atomik işlem destekleyen ortak depoya taşıyın.

Canlı ortamda sunucunun gizli ayarlarında `Mail__Host`, `Mail__Port` (varsayılan 587),
`Mail__Username`, `Mail__Password` ve `Mail__From` değerlerini tanımlayın.
SMTP sunucusu STARTTLS ve kullanıcı adı/parola ile gönderimi desteklemelidir.
Ayarlar eksikse veya gönderim başarısız olursa API 503 döner.

SMTP olmadan yerel deneme için proje kökünde
`dotnet user-secrets set Mail:LocalOutbox true --project backend/KadroGol.Api`
çalıştırın. Yalnızca Development ortamında ve SMTP sunucusu tanımlı değilken
mesajlar Windows'ta `%LOCALAPPDATA%\KadroGol\Mail` klasörüne .eml olarak yazılır.
Bu klasör doğrulama kodlarını içerir. Dosyaları paylaşmayın ve testten sonra temizleyin.

Kayıt endpoint’i `Player` ve `Manager` hesabı oluşturur; `Admin` rolü herkese açık kayıttan verilemez. Yerel geliştirmede isteğe bağlı admin hesabı için `SeedAdmin:Email` ve en az 10 karakterli `SeedAdmin:Password` değerlerini user-secrets’e ekleyin. Yalnızca `Development` ortamında ve değerler açıkça verilmişse parola hash’lenerek seed edilir. Üretimde varsayılan yönetici/parola oluşturulmaz.

```powershell
dotnet user-secrets set "SeedAdmin:Email" "admin@example.test"
dotnet user-secrets set "SeedAdmin:Password" "<en-az-10-karakterli-geliştirme-parolası>"
```

## Temel kararlar ve güvenlik

- Saha süresi `DurationMinutes` ile saklanır; varsayılanı 60 dakikadır ve 30–180 dakika aralığı kabul edilir. Çakışma `[başlangıç, bitiş)` aralıklarıyla kontrol edilir. Maç oluşturma ve istek onaylama işlemleri SQL Server serializable transaction içinde yürütülür; iptal edilen maçlar takvimi tutmaz.
- Katılım ücreti `TotalPrice / MaxPlayers` olup sunucu maç detay DTO’sunda hesaplanır. Maç ücretinin sıfır olması geçerlidir; kapasite en az 2’dir.
- Oyuncu profili il/ilçe alanları isteğe bağlıdır. Konumu olan oyuncular açık maçları ve ilanları varsayılan olarak kendi illerinde görür; konumu olmayan oyuncunun maç/ilan keşfi ülke geneline düşer. Yeni oyuncular bölümü ise konum yokken boş kalır ve kullanıcıya profilini tamamlama veya “Tüm Türkiye” seçme seçeneği verir. `allTurkey=true` aramayı Türkiye geneline açar. Belirli il/ilçe seçimleri `/api/locations/provinces` ve `/api/locations/provinces/{id}/districts` uçlarından alınır.
- İller ve ilçeler, [TurkiyeAPI 2025 sabit veri kümesinden](https://api.turkiyeapi.dev/v2/datasets/2025/provinces.json) uygulama içine gömülmüştür (81 il, 973 ilçe; kaynak deposu [ubeydeozdmr/turkiye-api](https://github.com/ubeydeozdmr/turkiye-api)). Kaynak; TÜİK MEDAS, PTT posta kodu ve Harita Genel Müdürlüğü verilerini belgeliyor; API bağımsız/açık kaynaklıdır, resmî bir devlet servisi değildir. Veri sürümü README’ye ve `backend/KadroGol.Business/Data/turkiye-locations-2025.json` dosyasına sabitlenmiştir; çalışma zamanında dış ağa ihtiyaç duyulmaz. Yeni profil, saha ve maç ilanlarında API il/ilçe çiftini bu katalogla doğrular.
- Harita anahtarı veya harita SDK’sı kullanılmıyor. Maç ve saha keşfi il/ilçe ile çalışan liste görünümünde kalır; dış servis veya anahtar olmadığında da çalışır.
- Bir maç kurucusu başlangıç oyuncusu olarak eklenir. Onay işlemi serializable transaction içinde kapasiteyi tekrar kontrol eder; kapasite dolunca maç `Full` olur.
- Maç kurucusu açık veya dolu maçını iptal edebilir. Tamamlama işlemi, maç süresi bittikten sonra yapılabilir. İki işlem de bekleyen istekleri reddeder, audit kaydı üretir ve tek transaction içinde kaydedilir.
- E-posta, maç isteği ve maç-oyuncu çiftleri unique index ile korunur. Başvuruyu aynı maçta ikinci kez oluşturmak veritabanı constraint’iyle de engellenir.
- Kullanıcı hesabı soft-disable edilir; kalıcı silme kullanılmaz. MatchPlayer/MatchRequest kayıtları maç silinince cascade, kullanıcı ve saha ilişkileri ise geçmiş veriyi korumak için restrict davranır. Audit actor silinirse `NULL` olur.
- Oyuncu geçmişi yalnızca `Completed` maçları içerir; iptal ve tamamlanmamış maçlar birlikte oynama sayımına dahil değildir.
- Token tarayıcıda `localStorage` içinde saklanır; bu XSS durumunda okunabilir. Üretim güvenlik değerlendirmesinde HttpOnly secure cookie/CSRF yaklaşımı düşünülmelidir.

## Endpoint grupları

- `POST /api/auth/verification-code`, `POST /api/auth/register`, `POST /api/auth/login`, `GET /api/me`, `PUT /api/me/profile`
- `GET /api/matches`, `GET /api/matches/{id}`, `POST /api/matches`
- `POST /api/matches/{id}/requests`, kurucu için istek listeleme ve karar endpoint’i
- Kurucu için `GET /api/me/matches` ve `POST /api/matches/{id}/status` (`Completed` veya `Cancelled`)
- Sosyal akış: Player rolüyle `GET /api/social/feed` filtreleri (`city`, `district`, `from`, `to`, `position`), `POST /api/social/posts`, ilgi için `PUT /api/social/posts/{postId}/interests/{Like|Interested}`, oyuncu arama ve maç daveti için `/api/social/players`, `/api/social/matches/{matchId}/invitations`, `/api/social/invitations` ve `/api/social/invitations/{id}/decision`.
- Yeni oyuncular: `GET /api/social/new-players` son 30 günde kaydolan, aktif ve profilinde toplulukta görünmeyi açık bırakmış Player hesaplarını listeler. Varsayılan olarak görüntüleyenin ilini kullanır; `city`, `district` ve `allTurkey=true` filtreleri desteklenir. Yanıtta yalnızca oyuncunun paylaştığı profil/avatar, konum ve mevki yıldızları bulunur; e-posta/telefon dönmez. Görünürlük tercihi `PUT /api/me/profile` ile değiştirilir; 30 günlük öne çıkarma süresinden sonra oyuncu normal oyuncu aramasında kalır.
- Konum: herkes için `GET /api/locations/provinces` ve `GET /api/locations/provinces/{provinceId}/districts`. Player için `GET /api/matches` ve `GET /api/social/feed`; ikisinde `allTurkey=true` ülke geneli arama sağlar, aksi halde profil ili varsayılan olur. Belirli il/ilçe `city` ve `district` ile gönderilir ve backend’de katalog karşısında doğrulanır.
- İlan sahibi e-postası yalnızca kullanıcı profilinde paylaşım izni açıksa ve istekte bulunan oyuncu maç kadrosuna onayla eklendiyse `GET /api/social/posts/{postId}/contact` üzerinden döner. Telefon saklanmaz veya akışta yayınlanmaz.
- Manager: `GET /api/manager/pitches`, saha CRUD temeli, saha maçları ve finans raporu
- `GET /api/social/players/{id}` toplulukta görünür oyuncunun profilini ve görünür takım arkadaşlarını döndürür.
- `POST /api/pitches/{id}/image` saha yöneticisinden `image` alanında JPEG veya PNG kabul eder.
- `GET /api/manager/pitches/{id}/matches` yalnızca sahanın yöneticisine rezervasyon saatlerini ve kurucunun e-postasını verir.
- `PUT /api/admin/users/{id}/role` rolü değiştirir. Önceki role ait erişim belirteci geçersiz olur.
- `POST /api/admin/pitches/{id}/reject` başvuruyu reddeder. Reddedilen sahalar bekleyen başvuru sayısına dahil edilmez.
- Admin panelinde oyuncu ve saha toplamları, bu hafta oynanan maçlar, hesap etkinliği ve denetim kayıtları gösterilir.

Tüm korumalı API uçları JWT ve rol politikası kullanır. İstemci menüleri role göre filtrelenir; API yetkilendirmesi asıl güvenlik sınırıdır. Sosyal ilan metni `MatchPost` içinde, maçın tekil konum/zaman/ücret/kadro verisi `Match` içinde tutulur; bir maça en fazla bir gönderi bağlanır. İlgi kayıtları `(MatchId, UserId, Type)`, oyuncu davetleri `(MatchId, InviteeId)` benzersiz indeksleriyle yinelenmeye karşı korunur. Davet kabulü kapasite kontrolüyle seri işlemde yapılır ve oyuncuyu `MatchPlayers` tablosuna ekler.

## Test

```powershell
dotnet test backend/KadroGol.Tests
dotnet build backend/KadroGol.Api
cd frontend; npm run build
```

Sosyal API testleri `WebApplicationFactory` ve yalıtılmış EF InMemory veritabanı kullanarak rol erişimini, il bazlı akışı, geçersiz konumu, yinelenen başvuruyu ve davet kararlarını sınar. SQL Server entegrasyon testleri migration’ları ayrı, geçici test veritabanlarına uygular; ardışık ve eşzamanlı rezervasyon çakışmalarını, eşzamanlı davet/katılım isteği onaylarında kapasite sınırını gerçek SQL Server üzerinde doğrular. Aynı saha ve saate yarışan maç oluşturma isteklerinden biri HTTP 400 almalıdır. Bu veritabanları test sonunda silinir; bağlantı kullanıcısının veritabanı oluşturma ve silme yetkisi olmalıdır.

SQL Server entegrasyon testlerini çalıştırmak için test bağlantı dizesini `KADROGOL_TEST_SQLSERVER` ortam değişkeni olarak verin. Örnek (Windows kimlik doğrulaması):

```powershell
$env:KADROGOL_TEST_SQLSERVER = "Server=localhost;Database=KadroGol;Integrated Security=True;TrustServerCertificate=True"
dotnet test backend/KadroGol.Tests
```

Bağlantı dizesi sır içeriyorsa onu shell geçmişine veya kaynak koda yazmayın; CI secret’ı ya da geçici ortam değişkeni üzerinden sağlayın. Değişken ayarlı değilse yalnızca SQL Server entegrasyon testleri atlanır; diğer testler çalışmaya devam eder.

Tarayıcı smoke testleri için API’yi `http://localhost:5000` adresinde çalıştırın. Frontend Vite sunucusunu gerekiyorsa test komutu başlatır. İlk kullanımda Chromium’u kurun ve testleri çalıştırın:

```powershell
cd frontend
npx playwright install chromium
npm run test:e2e
```

`npm run test:e2e` varsayılan olarak 5190 portunda ayrı bir Vite sunucusu ve 5189 portunda `KadroGol.E2E` API sunucusunu başlatır. Testler her çalıştırmada bellekte üç rol hesabı ve kayıt senaryolarında iki yeni hesap oluşturur. Geçici hesaplar SQL Server’a yazılmaz. SQL Server davranışı ayrı entegrasyon testleriyle doğrulanır.

Harici test ortamı için `E2E_API_ORIGIN` veya `E2E_BASE_URL` tanımlanırsa geçici sunucuların otomatik kurulumu devreden çıkar. Bu durumda `E2E_PLAYER_*`, `E2E_MANAGER_*`, `E2E_ADMIN_*`, `E2E_REGISTER_EMAIL` ve `E2E_REGISTER_MANAGER_EMAIL` değerlerini test ortamına göre ayarlayın.

## 12 haftalık teslim sırası

Eksik işler listesinde haftalık tarihler belirtilmediği için aşağıdaki sıra öneridir. Resmî yol haritasıyla eşleştirme bekliyor.

| Hafta | Teslim |
| --- | --- |
| 1 | Çözüm, katmanlar ve çalışma ortamı |
| 2 | EF Core modeli, geçişler ve kimlik doğrulama |
| 3 | Controller, DTO, doğrulama ve hata sözleşmesi |
| 4 | Maç arama, ilan ve kişi başı ücret |
| 5 | Maç organizasyonu, başvurular ve kararlar |
| 6 | Davetler, oyuncu profili ve ortak maçlar |
| 7 | Skor, geçmiş ve gösterge paneli |
| 8 | Saha başvurusu, görsel ve onay süreçleri |
| 9 | Rezervasyon takvimi ve finansal rapor |
| 10 | Admin kullanıcı yönetimi, istatistikler ve denetim kayıtları |
| 11 | SQL Server entegrasyon ve tarayıcı testleri |
| 12 | Kabul, mentör incelemesi ve dağıtım hazırlığı |

## Katkı akışı

Her modülü ayrı branch üzerinde geliştirin; değişiklikleri mentör onaylı Pull Request ile inceletin. Kullanıcı adına GitHub veya uzak depoda işlem yapılmaz.
