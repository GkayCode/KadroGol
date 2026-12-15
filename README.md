# KadroTamam

Türkçe halı saha maçı bulma, oyuncu eşleştirme ve saha yönetimi uygulaması.

## Teknoloji seçimi

Makinede .NET SDK 10.0.403 ve 11.0.100 kurulu. Microsoft’un [güncel destek politikasında](https://learn.microsoft.com/en-us/dotnet/core/releases-and-support) .NET 11 STS, .NET 10 ise en güncel LTS sürümüdür ve Kasım 2028’e kadar desteklenir. Backend ve test projeleri .NET 10 (`net10.0`) kullanır; ortak paket sürümleri merkezi tutulur. SQL Server için EF Core 10 Code First kullanılır.

Sakai’nin resmi [React deposu](https://github.com/primefaces/sakai-react) güncel olarak Next.js yapısındadır. Frontend Vite + React olduğundan şablon doğrudan taşınmadı; PrimeReact bileşenleriyle responsive, Sakai benzeri yan navigasyonlu panel kuruldu.

## Proje yapısı

- `backend/KadroTamam.Api`: Minimal Web API, EF Core modeli, JWT ve rol politikaları.
- `frontend`: React + TypeScript + Vite, PrimeReact, merkezi Axios ve Auth Context.
- `backend/KadroTamam.Tests`: Alan kuralları ve API entegrasyon testleri.
- `frontend/public/logo.png`: Uygulamanın resmi PNG logosu; menü, giriş/kayıt ekranı ve favicon’da kullanılır.

## Gereksinimler

- .NET SDK 10.0.x
- Node.js 22 veya uyumlu güncel LTS ve npm
- SQL Server 2022+ veya SQL Server container

## Yapılandırma

API sırlarını kaynak koduna eklemeyin. Local geliştirme için user-secrets kullanın:

```powershell
cd backend/KadroTamam.Api
dotnet user-secrets set "ConnectionStrings:Default" "Server=localhost;Database=KadroTamam;User Id=sa;Password=<güçlü-parola>;TrustServerCertificate=True"
dotnet user-secrets set "Jwt:Key" "<en-az-32-byte-rastgele-gizli-anahtar>"
dotnet user-secrets set "Jwt:Issuer" "KadroTamam"
dotnet user-secrets set "Jwt:Audience" "KadroTamam.Web"
```

Frontend için `frontend/.env.local` oluşturun:

```dotenv
VITE_API_URL=http://localhost:5000/api
```

Production’da connection string, JWT anahtarı, issuer/audience ve CORS origin değerlerini deployment secret/env yapılandırmasından sağlayın.

## Veritabanı ve çalıştırma

```powershell
dotnet tool install --global dotnet-ef --version 10.0.0
dotnet ef database update --project backend/KadroTamam.Api
dotnet run --project backend/KadroTamam.Api --urls http://localhost:5000
```

Geliştirme ortamında Swagger `/swagger` altında açılır. İstemciyi ikinci terminalde çalıştırın:

```powershell
cd frontend
npm install
npm run dev
```

Kayıt endpoint’i `Player` ve `Manager` hesabı oluşturur; `Admin` rolü herkese açık kayıttan verilemez. Yerel geliştirmede isteğe bağlı admin hesabı için `SeedAdmin:Email` ve en az 10 karakterli `SeedAdmin:Password` değerlerini user-secrets’e ekleyin. Yalnızca `Development` ortamında ve değerler açıkça verilmişse parola hash’lenerek seed edilir. Üretimde varsayılan yönetici/parola oluşturulmaz.

```powershell
dotnet user-secrets set "SeedAdmin:Email" "admin@example.test"
dotnet user-secrets set "SeedAdmin:Password" "<en-az-10-karakterli-geliştirme-parolası>"
```

## Temel kararlar ve güvenlik

- Saha süresi `DurationMinutes` ile saklanır; varsayılanı 60 dakikadır ve 30–180 dakika aralığı kabul edilir. Çakışma `[başlangıç, bitiş)` aralıklarıyla kontrol edilir. Maç oluşturma ve istek onaylama işlemleri SQL Server serializable transaction içinde yürütülür; iptal edilen maçlar takvimi tutmaz.
- Katılım ücreti `TotalPrice / MaxPlayers` olup sunucu maç detay DTO’sunda hesaplanır. Maç ücretinin sıfır olması geçerlidir; kapasite en az 2’dir.
- Oyuncu profili il/ilçe alanları isteğe bağlıdır. Konumu olan oyuncular açık maçları ve ilanları varsayılan olarak kendi illerinde görür; konumu olmayan oyuncunun maç/ilan keşfi ülke geneline düşer. Yeni oyuncular bölümü ise konum yokken boş kalır ve kullanıcıya profilini tamamlama veya “Tüm Türkiye” seçme seçeneği verir. `allTurkey=true` aramayı Türkiye geneline açar. Belirli il/ilçe seçimleri `/api/locations/provinces` ve `/api/locations/provinces/{id}/districts` uçlarından alınır.
- İller ve ilçeler, [TurkiyeAPI 2025 sabit veri kümesinden](https://api.turkiyeapi.dev/v2/datasets/2025/provinces.json) uygulama içine gömülmüştür (81 il, 973 ilçe; kaynak deposu [ubeydeozdmr/turkiye-api](https://github.com/ubeydeozdmr/turkiye-api)). Kaynak; TÜİK MEDAS, PTT posta kodu ve Harita Genel Müdürlüğü verilerini belgeliyor; API bağımsız/açık kaynaklıdır, resmî bir devlet servisi değildir. Veri sürümü README’ye ve `backend/KadroTamam.Api/Data/turkiye-locations-2025.json` dosyasına sabitlenmiştir; çalışma zamanında dış ağa ihtiyaç duyulmaz. Yeni profil, saha ve maç ilanlarında API il/ilçe çiftini bu katalogla doğrular.
- Harita anahtarı veya harita SDK’sı kullanılmıyor. Maç ve saha keşfi il/ilçe ile çalışan liste görünümünde kalır; dış servis veya anahtar olmadığında da çalışır.
- Bir maç kurucusu başlangıç oyuncusu olarak eklenir. Onay işlemi serializable transaction içinde kapasiteyi tekrar kontrol eder; kapasite dolunca maç `Full` olur.
- Maç kurucusu açık veya dolu maçını iptal edebilir. Tamamlama işlemi, maç süresi bittikten sonra yapılabilir. İki işlem de bekleyen istekleri reddeder, audit kaydı üretir ve tek transaction içinde kaydedilir.
- E-posta, maç isteği ve maç-oyuncu çiftleri unique index ile korunur. Başvuruyu aynı maçta ikinci kez oluşturmak veritabanı constraint’iyle de engellenir.
- Kullanıcı hesabı soft-disable edilir; kalıcı silme kullanılmaz. MatchPlayer/MatchRequest kayıtları maç silinince cascade, kullanıcı ve saha ilişkileri ise geçmiş veriyi korumak için restrict davranır. Audit actor silinirse `NULL` olur.
- Oyuncu geçmişi yalnızca `Completed` maçları içerir; iptal ve tamamlanmamış maçlar birlikte oynama sayımına dahil değildir.
- Token tarayıcıda `localStorage` içinde saklanır; bu XSS durumunda okunabilir. Üretim güvenlik değerlendirmesinde HttpOnly secure cookie/CSRF yaklaşımı düşünülmelidir.

## Endpoint grupları

- `POST /api/auth/register`, `POST /api/auth/login`, `GET /api/me`, `PUT /api/me/profile`
- `GET /api/matches`, `GET /api/matches/{id}`, `POST /api/matches`
- `POST /api/matches/{id}/requests`, kurucu için istek listeleme ve karar endpoint’i
- Kurucu için `GET /api/me/matches` ve `POST /api/matches/{id}/status` (`Completed` veya `Cancelled`)
- Sosyal akış: Player rolüyle `GET /api/social/feed` filtreleri (`city`, `district`, `from`, `to`, `position`), `POST /api/social/posts`, ilgi için `PUT /api/social/posts/{postId}/interests/{Like|Interested}`, oyuncu arama ve maç daveti için `/api/social/players`, `/api/social/matches/{matchId}/invitations`, `/api/social/invitations` ve `/api/social/invitations/{id}/decision`.
- Yeni oyuncular: `GET /api/social/new-players` son 30 günde kaydolan, aktif ve profilinde toplulukta görünmeyi açık bırakmış Player hesaplarını listeler. Varsayılan olarak görüntüleyenin ilini kullanır; `city`, `district` ve `allTurkey=true` filtreleri desteklenir. Yanıtta yalnızca oyuncunun paylaştığı profil/avatar, konum ve mevki yıldızları bulunur; e-posta/telefon dönmez. Görünürlük tercihi `PUT /api/me/profile` ile değiştirilir; 30 günlük öne çıkarma süresinden sonra oyuncu normal oyuncu aramasında kalır.
- Konum: herkes için `GET /api/locations/provinces` ve `GET /api/locations/provinces/{provinceId}/districts`. Player için `GET /api/matches` ve `GET /api/social/feed`; ikisinde `allTurkey=true` ülke geneli arama sağlar, aksi halde profil ili varsayılan olur. Belirli il/ilçe `city` ve `district` ile gönderilir ve backend’de katalog karşısında doğrulanır.
- İlan sahibi e-postası yalnızca kullanıcı profilinde paylaşım izni açıksa ve istekte bulunan oyuncu maç kadrosuna onayla eklendiyse `GET /api/social/posts/{postId}/contact` üzerinden döner. Telefon saklanmaz veya akışta yayınlanmaz.
- Manager: `GET /api/manager/pitches`, saha CRUD temeli, saha maçları ve finans raporu
- Admin: istatistikler, kullanıcı arama/etkinlik, pasif saha listesi/onayı ve audit

Tüm korumalı API uçları JWT ve rol politikası kullanır. İstemci menüleri role göre filtrelenir; API yetkilendirmesi asıl güvenlik sınırıdır. Sosyal ilan metni `MatchPost` içinde, maçın tekil konum/zaman/ücret/kadro verisi `Match` içinde tutulur; bir maça en fazla bir gönderi bağlanır. İlgi kayıtları `(MatchId, UserId, Type)`, oyuncu davetleri `(MatchId, InviteeId)` benzersiz indeksleriyle yinelenmeye karşı korunur. Davet kabulü kapasite kontrolüyle seri işlemde yapılır ve oyuncuyu `MatchPlayers` tablosuna ekler.

## Test

```powershell
dotnet test backend/KadroTamam.Tests
dotnet build backend/KadroTamam.Api
cd frontend; npm run build
```

Sosyal API testleri `WebApplicationFactory` ve yalıtılmış EF InMemory veritabanı kullanarak rol erişimini, il bazlı akışı, geçersiz konumu, yinelenen başvuruyu ve davet kararlarını sınar. SQL Server entegrasyon testleri migration’ları ayrı, geçici test veritabanlarına uygular; ardışık ve eşzamanlı rezervasyon çakışmalarını, eşzamanlı davet/katılım isteği onaylarında kapasite sınırını gerçek SQL Server üzerinde doğrular. Aynı saha ve saate yarışan maç oluşturma isteklerinden biri HTTP 400 almalıdır. Bu veritabanları test sonunda silinir; bağlantı kullanıcısının veritabanı oluşturma ve silme yetkisi olmalıdır.

SQL Server entegrasyon testlerini çalıştırmak için test bağlantı dizesini `KADROTAMAM_TEST_SQLSERVER` ortam değişkeni olarak verin. Örnek (Windows kimlik doğrulaması):

```powershell
$env:KADROTAMAM_TEST_SQLSERVER = "Server=localhost;Database=KadroTamam;Integrated Security=True;TrustServerCertificate=True"
dotnet test backend/KadroTamam.Tests
```

Bağlantı dizesi sır içeriyorsa onu shell geçmişine veya kaynak koda yazmayın; CI secret’ı ya da geçici ortam değişkeni üzerinden sağlayın. Değişken ayarlı değilse yalnızca SQL Server entegrasyon testleri atlanır; diğer testler çalışmaya devam eder.

Tarayıcı smoke testleri için API’yi `http://localhost:5000` adresinde çalıştırın. Frontend Vite sunucusunu gerekiyorsa test komutu başlatır. İlk kullanımda Chromium’u kurun ve testleri çalıştırın:

```powershell
cd frontend
npx playwright install chromium
npm run test:e2e
```

Misafir ve mobil giriş testleri kimlik bilgisi istemez. Oyuncu, saha yöneticisi ve admin akışlarını da çalıştırmak için ilgili `E2E_PLAYER_*`, `E2E_MANAGER_*` ve `E2E_ADMIN_*` e-posta/parola ortam değişkenlerini yerel test hesaplarıyla tanımlayın; tanımlanmayan rol senaryoları atlanır. Bu değerleri kaynak koda eklemeyin.

## 12 haftalık teslim sırası

İstenen yol haritası PDF’si depoda bulunmadığından sıra ürün gereksinimlerine göre belirlendi: 1–2. hafta kimlik/doğrulama ve veri modeli; 3–4. hafta maç arama/oluşturma ve oyuncu istekleri; 5–6. hafta saha yönetimi ve rezervasyon; 7. hafta finans ve oyuncu sosyal geçmişi; 8–9. hafta admin onay/audit ve rol bazlı arayüz; 10. hafta mobil erişilebilirlik ve hata durumları; 11. hafta iş kuralı testleri ve migration; 12. hafta kabul, güvenlik gözden geçirmesi ve dağıtım hazırlığı. Bu sıradaki uygulama modülleri, sosyal akış ve yeni oyuncu keşfi depoda yer alıyor. Üretime geçişten önce ortam sırları/CORS ayarları yapılmalı ve SQL Server entegrasyon testleri `KADROTAMAM_TEST_SQLSERVER` ile çalıştırılmalıdır.

## Katkı akışı

Her modülü ayrı branch üzerinde geliştirin; değişiklikleri mentör onaylı Pull Request ile inceletin. Kullanıcı adına GitHub veya uzak depoda işlem yapılmaz.
