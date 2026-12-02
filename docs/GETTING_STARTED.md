# CDIP — Kurulum ve Çalıştırma Rehberi

Bu rehber, Customer Data Import Platform (CDIP) uygulamasını temiz bir repository kopyasından çalıştırmak, örnek CSV ile doğrulamak ve yerel geliştirme ortamını hazırlamak için gerekli adımları içerir.

**Önerilen yöntem Docker Compose'dur.** Bu yöntemde API, Worker, React arayüzü, PostgreSQL ve RabbitMQ birlikte çalışır. Veritabanı migration'ları ve RabbitMQ dead-letter policy otomatik uygulanır.

## 1. Ön koşullar

| Gereksinim | Docker kurulumu | Manuel geliştirme |
|---|:---:|:---:|
| Git | Evet | Evet |
| Docker Desktop veya Docker Engine + Compose v2 | Evet | Evet |
| .NET 10 SDK | Hayır | Evet |
| Node.js 22.12+ (desteklenen LTS sürümü) ve npm | Hayır | Evet |
| İlk image/bağımlılık indirmeleri için internet | Evet | Evet |

Windows üzerinde Docker Desktop'ın Linux container modunda çalışması gerekir. Visual Studio zorunlu değildir. VS Code, PowerShell ve Git yeterlidir.

Kontrol komutları:

```powershell
git --version
docker version
docker compose version
```

Komutlar Windows PowerShell için verilmiştir. Docker Compose komutları diğer platformlarda da aynıdır. Repository ana dizini, `CDIP.sln` ve `docker-compose.yml` dosyalarının bulunduğu dizindir.

## 2. Repository ve ortam değişkenleri

GitHub'daki repository sayfasından **Code** menüsündeki klonlama adresini kullanın. Repository erişimi gerekiyorsa önce daveti kabul edin. Klonlanan CDIP dizinine girin. GitHub Desktop ile de klonlayabilirsiniz.

İlk kurulumda `.env.example` dosyasını `.env` olarak kopyalayın:

```powershell
Copy-Item .env.example .env
```

Linux/macOS: `cp .env.example .env`.

Mevcut `.env` dosyanız varsa üzerine yazmayın. Bu dosyadaki üç değeri kendi secret değerlerinizle doldurun:

```dotenv
POSTGRES_PASSWORD=CHANGE_ME
RABBITMQ_PASSWORD=CHANGE_ME
API_KEY=CHANGE_ME_WITH_64_HEX_CHARACTERS
```

| Değişken | Açıklama |
|---|---|
| `POSTGRES_PASSWORD` | `cdip_user` PostgreSQL kullanıcısının parolası |
| `RABBITMQ_PASSWORD` | `cdip_user` RabbitMQ kullanıcısının parolası |
| `API_KEY` | API ve yönetim paneli girişinde kullanılan 64 hexadecimal karakterlik anahtar |

Örnek placeholder değerlerini kullanmayın. Bağlantı dizesi ve Compose ayrıştırma sorunlarını önlemek için rastgele hexadecimal parolalar kullanılabilir.

### 2.1. Secret üretimi

Yeni bir kurulumda aşağıdaki PowerShell fonksiyonuyla her secret için bağımsız bir değer üretilebilir. Bu komutlar dosyaları değiştirmez; üretilen değerleri `.env` dosyasındaki ilgili alanlara yazın.

```powershell
function New-CdipSecret {
    $bytes = New-Object byte[] 32
    $rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    try {
        $rng.GetBytes($bytes)
        [BitConverter]::ToString($bytes).Replace('-', '').ToLowerInvariant()
    }
    finally {
        $rng.Dispose()
    }
}

Write-Host "POSTGRES_PASSWORD=$(New-CdipSecret)"
Write-Host "RABBITMQ_PASSWORD=$(New-CdipSecret)"
Write-Host "API_KEY=$(New-CdipSecret)"
```

OpenSSL bulunan bir Bash ortamında `openssl rand -hex 32` komutunu her değer için ayrı ayrı çalıştırabilirsiniz.

> `.env` dosyasını, User Secrets değerlerini ve gerçek anahtarları Git'e eklemeyin. Terminal çıktısındaki secret değerlerini paylaşmayın. Mevcut PostgreSQL/RabbitMQ volume'ları kullanılıyorsa `.env` parolasını değiştirmek, daha önce oluşturulmuş kullanıcının parolasını otomatik değiştirmez.

## 3. Docker ile tam kurulum (önerilen)

### 3.1. Portları ve yapılandırmayı kontrol edin

Docker ortamı ile manuel geliştirme ortamı aynı host portlarını kullanır; ikisini aynı anda çalıştırmayın. Eski API, Worker, Vite ve geliştirme container'ları çalışıyorsa durdurun.

Repository ana dizininde:

```powershell
docker compose config --quiet
docker compose config --services
```

İlk komutun hata vermemesi, ikinci komutun yedi servisi listelemesi beklenir. Secret değerleri açığa çıkabileceğinden tam `docker compose config` çıktısını paylaşmayın.

### 3.2. Uygulamayı başlatın

```powershell
docker compose up -d --build
docker compose ps -a
```

İlk build sırasında .NET, Node.js, Nginx ve diğer gerekli image'lar indirilebilir. Ayrı bir `dotnet run`, `npm install`, `dotnet ef database update` veya RabbitMQ policy komutu çalıştırmanız gerekmez.

| Servis | Beklenen durum | İşlev |
|---|---|---|
| `postgres` | Up (healthy) | PostgreSQL 17 |
| `rabbitmq` | Up (healthy) | RabbitMQ 4.3 Management |
| `migrator` | Exited (0) | EF Core migration'larını uygular |
| `rabbitmq-init` | Exited (0) | Dead-letter policy oluşturur/günceller |
| `api` | Up | REST API |
| `worker` | Up | Outbox dispatcher ve import consumer'ları |
| `frontend` | Up | Nginx üzerinden React arayüzü |

`migrator` ve `rabbitmq-init` tek seferlik servislerdir. `Exited (0)` başarılı bitiş anlamına gelir. Diğer servislerde beklenmedik kapanma/restart görülürse logları inceleyin:

```powershell
docker compose logs --tail 100 migrator rabbitmq-init
docker compose logs --tail 100 api worker frontend
```

### 3.3. Erişim adresleri

| Bileşen | Host adresi | Bilgi |
|---|---|---|
| Yönetim paneli | http://localhost:5173 | `.env` dosyasındaki `API_KEY` ile giriş |
| REST API | http://localhost:5080 | `X-Api-Key` header'ı |
| RabbitMQ Management | http://localhost:15672 | Kullanıcı: `cdip_user`, parola: `RABBITMQ_PASSWORD` |
| RabbitMQ AMQP | localhost:5672 | Virtual host: `cdip` |
| PostgreSQL | localhost:5432 | DB: `cdip_db`, kullanıcı: `cdip_user`, parola: `POSTGRES_PASSWORD` |

Docker içerisindeki frontend, `/api/` isteklerini Nginx üzerinden `api:8080` servisine iletir. Host portları loopback adresine bağlanır. Bu kurulum yerel demo içindir; internete açılmamalıdır.

### 3.4. Otomatik başlangıç ve kalıcı veriler

- PostgreSQL hazır olduktan sonra `migrator` mevcut migration'ları uygular.
- RabbitMQ hazır olduktan sonra `rabbitmq-init` DLQ policy'yi tanımlar.
- Worker, migration ve RabbitMQ init başarıyla tamamlandıktan sonra başlar.
- API ve Worker aynı `/app/storage` alanına erişir.
- Worker varsayılan olarak iki consumer çalıştırır. Compose dosyasındaki `ImportProcessing__ConsumerCount` değeri 1–8 arasında ayarlanabilir; değişiklikten sonra Worker container'ını yeniden oluşturmak gerekir (`docker compose up -d worker`).

| Named volume | İçerik |
|---|---|
| `cdip-full_postgres_data` | Import geçmişi, müşteri, hata, batch ve outbox kayıtları |
| `cdip-full_rabbitmq_data` | Broker verileri |
| `cdip-full_import_storage` | Yüklenen CSV dosyaları |

Yukarıdaki volume adları varsayılan `cdip-full` Compose proje adı için geçerlidir. Manuel geliştirme ortamından ayrıdır.

## 4. İlk import işlemini doğrulayın

1. http://localhost:5173 adresini açın ve `.env` dosyanızdaki API Key ile giriş yapın.
2. Dashboard üzerinden [`../samples/customers-10000.csv`](../samples/customers-10000.csv) dosyasını seçip yükleyin (repository içindeki `samples/customers-10000.csv`).
3. Import detay sayfasında ilerlemeyi ve nihai durumu takip edin. Dosya kabul edildikten sonra tarayıcının açık kalması gerekmez; sunucu ve Worker çalışmaya devam etmelidir.
4. Hata listesini inceleyin ve CSV hata raporunu indirin.

Boş veritabanında, örnek dosya için beklenen sonuç:

| Kontrol | Beklenen |
|---|---:|
| Total Rows | 10.000 |
| Processed Rows | 10.000 |
| Successful Rows | 8.500 |
| Failed Rows | 1.000 |
| Duplicate Rows | 500 |
| Progress | %100 |
| Status | `PartiallyCompleted` |
| Batch sayısı | 2 |

Hata raporu 1.500 mantıksal kayıt içerir. Tırnak içindeki satır sonları nedeniyle fiziksel satır sayısı farklı olabilir. Windows'ta doğrulamak için:

```powershell
$reportPath = Read-Host 'Indirilen hata raporunun tam yolu'
$records = @(Import-Csv -LiteralPath $reportPath)
$records.Count
$records | Group-Object 'Error Type' | Select-Object Name, Count
```

Aynı CSV'yi yeniden yüklediğinizde mevcut işlem döndürülür; yeni bir ImportJob oluşmaz. Örnek CSV'nin başka bir sürümünü veya aynı müşteri anahtarlarını içeren başka dosyaları daha önce işlediyseniz başarı/mükerrer dağılımı farklı olabilir.

### 4.1. API üzerinden kontrol

Postman'de `GET http://localhost:5080/api/imports/summary` isteğini oluşturun ve Headers bölümünde `X-Api-Key` değerini tanımlayın. Geçerli anahtarla HTTP 200 ve JSON istatistikleri beklenir. Anahtar gönderilmezse veya geçersizse HTTP 401 döner.

CSV yükleme için `POST http://localhost:5080/api/imports` adresine `multipart/form-data` ile `file` isimli File alanı gönderilir. Yeni işlem HTTP 202; aynı içerikli dosya HTTP 200 döndürür. İstek ve cevap detayları için [API_REFERENCE.md](API_REFERENCE.md).

## 5. Durdurma ve yeniden başlatma

```powershell
docker compose down
docker compose up -d
```

Named volume'lar korunur. Daha önce yüklenen dosyalar ve işlem geçmişi yeniden başlatma sonrasında erişilebilir olmalıdır. Kaynak kod değişikliklerinden sonra `docker compose up -d --build` kullanın.

> **Veri silme uyarısı:** `docker compose down -v` kalıcı volume'ları siler. Normal kapatma, yeniden başlatma veya hata giderme sırasında kullanmayın. Yalnızca tüm ilgili verilerin bilinçli olarak silinmesi istendiğinde kullanılmalıdır.

## 6. Manuel geliştirme ortamı (alternatif)

Bu yöntem kaynak kod üzerinde geliştirme ve debug yapmak isteyenler içindir. PostgreSQL ve RabbitMQ Docker'da çalışır; API, Worker ve frontend host üzerinde çalıştırılır.

### 6.1. SDK ve geliştirme araçları

```powershell
dotnet --version
node --version
npm.cmd --version
```

.NET 10 SDK (geliştirmede kullanılan sürüm: 10.0.404) gerekir. Frontend için desteklenen Node.js LTS sürümü kullanın (22.12 veya üzeri). Windows PowerShell'de script çalıştırma politikası `npm.ps1` dosyasını engelliyorsa `npm.cmd` kullanın.

### 6.2. Altyapı container'larını başlatın

Tam Docker ortamı çalışıyorsa önce ana Compose dosyasıyla durdurun:

```powershell
docker compose down
```

Repository ana dizininden yalnızca geliştirme altyapısını başlatın:

```powershell
docker compose -p cdip -f docker-compose.dev.yml up -d
docker compose -p cdip -f docker-compose.dev.yml ps
```

Bu dosya önceki PostgreSQL ve RabbitMQ geliştirme yapılandırmasıdır. `cdip` proje adı eski varsayılan repository proje adına karşılık gelir. Eski ortamı farklı bir proje adıyla oluşturduysanız, eski volume'ları kullanmak için o proje adını koruyun. PostgreSQL ve RabbitMQ'nun hazır olmasını kontrol edin.

Geliştirme RabbitMQ ortamında DLQ policy bir kez manuel olarak tanımlanmalıdır:

```powershell
docker --% exec cdip-rabbitmq rabbitmqctl set_policy -p cdip cdip-import-dlx "^cdip[.]import[.]requested$" "{\"dead-letter-exchange\":\"\",\"dead-letter-routing-key\":\"cdip.import.dead\"}" --apply-to queues

docker exec cdip-rabbitmq rabbitmqctl list_policies -p cdip
```

Komut eski geliştirme Compose dosyasındaki `cdip-rabbitmq` container adını kullanır. Tam Docker kurulumunda bu işlem zaten `rabbitmq-init` tarafından yapılır.

### 6.3. User Secrets

`.env` Compose tarafından okunur; host üzerinde çalışan .NET uygulamalarına otomatik aktarılmaz. API ve Worker için User Secrets ayrı ayrı tanımlanmalıdır.

Repository ana dizininde, aşağıdaki değerleri `.env` dosyanızda kullandığınız gerçek parolalarla değiştirin. Mevcut geliştirme volume'unda farklı parola ile oluşturulmuş bir kullanıcı varsa o parolayı kullanın. Basit hexadecimal parolalar bağlantı dizesi ayrıştırma sorunlarını önler.

```powershell
$pgPassword = Read-Host 'PostgreSQL parolasi'
$rabbitPassword = Read-Host 'RabbitMQ parolasi'
$apiKey = Read-Host '64 karakterlik API Key'
$connection = "Host=localhost;Port=5432;Database=cdip_db;Username=cdip_user;Password=$pgPassword"

dotnet user-secrets set 'ConnectionStrings:CDIP' $connection --project src/CDIP.Api
dotnet user-secrets set 'Security:ApiKey' $apiKey --project src/CDIP.Api
dotnet user-secrets set 'ConnectionStrings:CDIP' $connection --project src/CDIP.Worker
dotnet user-secrets set 'RabbitMQ:Password' $rabbitPassword --project src/CDIP.Worker

Remove-Variable pgPassword, rabbitPassword, apiKey, connection
```

User Secrets ID repository'deki proje dosyalarında tanımlı olmalıdır. Eksik olduğuna dair hata alınırsa ilgili proje için `dotnet user-secrets init --project src/CDIP.Api` veya `dotnet user-secrets init --project src/CDIP.Worker` çalıştırıp ilgili set komutlarını tekrarlayın.

API ve Worker'ın Development ortamında çalıştırılması önemlidir. Önceden açığa çıkmış API Key varsa host User Secrets değerini de yenisiyle değiştirin. Bu komutların kullandığı gerçek secret değerlerini veya `dotnet user-secrets list` çıktısını paylaşmayın.

### 6.4. Migration ve build

Repository ana dizininden:

```powershell
dotnet restore CDIP.sln
dotnet build CDIP.sln
dotnet tool restore
dotnet ef database update --project src/CDIP.Infrastructure --startup-project src/CDIP.Api -- --environment Development
```

Mevcut migration'lar uygulanır; yeni bir migration oluşturulması gerekmez. Repository'deki yerel .NET tool manifest'i `dotnet ef` sürümünün geri yüklenmesini sağlar. Manifest bulunmuyorsa, geliştirmede kullanılan EF CLI sürümü 10.0.15 idi; gerekirse bu sürümü yükleyin (`dotnet tool install --global dotnet-ef --version 10.0.15`).

### 6.5. API, Worker ve frontend'i çalıştırın

Üç ayrı terminal açın. Her komut bloğuna repository ana dizininden başlayın.

**Terminal 1 — API**

```powershell
cd src/CDIP.Api
dotnet run --no-launch-profile -- --environment Development --urls http://localhost:5080
```

**Terminal 2 — Worker**

```powershell
cd src/CDIP.Worker
dotnet run --no-launch-profile -- --environment Development
```

**Terminal 3 — Frontend**

```powershell
cd frontend
npm.cmd ci
npm.cmd run dev
```

Windows dışındaki ortamlarda `npm.cmd` yerine `npm` kullanın. Frontend'in varsayılan API adresi `http://localhost:5080/api` şeklindedir. Gerekirse `frontend/.env.local` içinde `VITE_API_BASE_URL=http://localhost:5080/api` tanımlanabilir; API Key bu değişkene veya frontend kaynak koduna yazılmaz.

http://localhost:5173 adresini açıp User Secrets içinde tanımladığınız API Key ile giriş yapın.

### 6.6. Yerel storage ve ayarlar

API ve Worker kendi proje dizinlerinden çalıştırıldığında `FileStorage:RootPath` için `../../.storage` aynı repository kökündeki `.storage` dizinine karşılık gelir. Her iki uygulamanın aynı storage dizinini kullanması gerekir. Docker ortamında ise bu yol `/app/storage` olarak override edilir.

| Ayar | Varsayılan |
|---|---|
| `FileStorage:MaxFileSizeBytes` | 536870912 (512 MiB) |
| `ImportProcessing:ConsumerCount` | 2 |
| `RabbitMQ:Host` (yerel) | localhost |
| `RabbitMQ:Port` | 5672 |
| `RabbitMQ:VirtualHost` | cdip |
| `Cors:AllowedOrigins:0` | http://localhost:5173 |
| `Database:MigrateOnly` (normal API) | false |

Batch boyutu 5.000 kayıttır. Tek dosyada en fazla 1.000.000 kayıt desteklenir. CSV başlıkları ve validasyon kuralları [README](../README.md) içinde açıklanır.

## 7. Testler

Docker Desktop açıkken repository ana dizininden:

```powershell
dotnet build CDIP.sln
dotnet test CDIP.sln
```

Testcontainers tabanlı PostgreSQL/RabbitMQ integration testleri kendi test container'larını kullanır. Testlerin geçmesi için geliştirme API'sinin veya Worker'ın çalışması gerekmez.

Frontend build kontrolü:

```powershell
cd frontend
npm.cmd ci
npm.cmd run build
```

Ölçülmüş performans ve recovery senaryoları için [PERFORMANCE_REPORT.md](PERFORMANCE_REPORT.md).

## 8. Sık karşılaşılan sorunlar

| Belirti | Kontrol / çözüm |
|---|---|
| `docker compose` bağlantı hatası | Docker Desktop açık mı, Linux container modu etkin mi? |
| `port is already allocated` | Eski geliştirme container'larını veya yerel API/Vite süreçlerini durdurun. |
| `migrator` Exited (0) | Normal; migration tamamlandı. Exited (0) dışındaki durumlarda `docker compose logs migrator`. |
| `rabbitmq-init` başarısız | `docker compose logs rabbitmq-init`; RabbitMQ health, `.env` parolası ve policy JSON dosyasını kontrol edin. |
| API Key ile giriş yapılamıyor / HTTP 401 | Docker için `.env`, manuel kurulum için API User Secrets anahtarını kullanın. 64 hexadecimal karakter olmalı; eski oturumu kapatıp tekrar giriş yapın. |
| Failed to fetch / bağlantı hatası | API'nin ayakta olduğunu, doğru port ve frontend API adresini kontrol edin. Docker için `docker compose logs api frontend`. |
| Manuel geliştirmede CORS hatası | Frontend'i `http://localhost:5173` adresinden açın; API CORS origin ayarını kontrol edin. |
| `npm.ps1 cannot be loaded` | `npm.cmd ci` ve `npm.cmd run dev` kullanın. Execution Policy değiştirmek zorunlu değildir. |
| PostgreSQL/RabbitMQ authentication hatası | Mevcut volume'lardaki kullanıcı parolalarıyla `.env` ve User Secrets değerleri eşleşmeli. Volume'ları silmeden önce durumu inceleyin. |
| Import uzun süre Pending | Worker/outbox dispatcher çalışıyor mu? `docker compose logs --tail 100 worker` ile bağlantı ve yayınlama hatalarını kontrol edin. |
| Worker kesintisinden sonra Processing bekliyor | Lease süresinin dolması (en çok yaklaşık iki dakika, broker yeniden teslimat süresi ayrıca etkileyebilir) ve yeniden deneme gerekebilir. Checkpoint kayıtlarını silmeyin. |
| Storage erişim hatası | API ve Worker aynı dizini/volume'u kullanmalı; Docker'da yazma izinlerini, yerelde göreli yolu kontrol edin. |
| CSV export Postman'de metin gösteriyor | Send and Download seçeneğini kullanın veya frontend'deki CSV indirme düğmesine basın. |
| CSV fiziksel satır sayısı hata sayısından büyük | Tırnak içindeki satır sonları mümkündür. `Import-Csv` ile mantıksal kayıtları sayın. |

Gerekirse RabbitMQ policy ve queue durumunu Docker ortamında inceleyin:

```powershell
docker compose exec rabbitmq rabbitmqctl list_policies -p cdip
docker compose exec rabbitmq rabbitmqctl list_queues -p cdip name messages_ready messages_unacknowledged consumers
```

## 9. Bakım ve güvenlik notları

- API Key tek operatörlü yerel demo için tasarlanmıştır. HTTPS, kullanıcı bazlı yetkilendirme ve çok kullanıcılı izolasyon production ortamında ayrıca ele alınmalıdır.
- Hata raporları ve CSV dosyaları müşteri bilgileri içerebilir. Testlerde sentetik veri kullanın; gerçek dosyaları Git'e veya loglara eklemeyin.
- `scripts/cleanup-orphan-files.ps1` yalnızca manuel geliştirme ortamındaki `.storage` ve eski `cdip-postgres` container'ı için hazırlanmıştır. Tam Docker named volume'larında doğrudan kullanılmaz. Silme işlemi öncesinde tüm API ve Worker süreçlerini durdurun; PostgreSQL erişilebilir kalmalıdır. Önce dry run yapın, ardından yalnızca sonuçlar doğruysa `-Apply` kullanın.
- Normal kapatma için `docker compose down`; manuel geliştirme altyapısı için `docker compose -p cdip -f docker-compose.dev.yml down` kullanın. `-v` parametresi eklemeyin.

## 10. Diğer dokümanlar

- [Proje özeti ve hızlı başlangıç](../README.md)
- [Mimari tasarım](ARCHITECTURE.md)
- [REST API referansı](API_REFERENCE.md)
- [Performans ve recovery raporu](PERFORMANCE_REPORT.md)
- [İlk gereksinim dokümanı](REQUIREMENTS.md)
- [Mimari karar kayıtları](adr/)
