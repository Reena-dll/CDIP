# Customer Data Import Platform (CDIP)

**.NET 10 · PostgreSQL · RabbitMQ · React · Docker Compose**

CDIP, farklı kaynaklardan gelen müşteri verilerini CSV dosyaları üzerinden merkezi bir PostgreSQL veritabanına aktarmak için geliştirilmiş yüksek hacimli veri işleme platformudur. Tek dosyada **1.000.000 müşteri kaydına** kadar destek sağlar. API dosyayı kabul eder; ayrı Worker uygulaması validasyon, mükerrer kayıt kontrolü ve toplu aktarımı arka planda gerçekleştirir. React yönetim paneli üzerinden işlemler takip edilebilir.

## Özellikler

- UTF-8 CSV, 512 MiB dosya boyutu sınırı, streaming okuma ve 5.000 kayıtlık batch'ler.
- RabbitMQ ile asenkron işleme; sunucu çalıştığı sürece tarayıcı kapatılsa bile aktarım devam eder.
- PostgreSQL Binary COPY ve geçici staging tabloları.
- Customer ID, National ID ve normalize edilmiş Email için global benzersizlik; mevcut müşteriler güncellenmez.
- SHA-256 ile dosya idempotency, Transactional Outbox, publisher confirms, retry ve DLQ.
- Batch checkpoint, lease ve fencing ile kesinti sonrası devam etme.
- Dosya seviyesinde paralel işleme (varsayılan 2 Consumer).
- İşlem geçmişi, canlıya yakın ilerleme takibi, sayfalı hata listesi ve streaming CSV export.
- API Key erişim kontrolü, CORS ve kalıcı Docker volume'ları.

## Hızlı başlangıç

### 1. Gereksinimler ve ortam değişkenleri

Git, Docker Desktop veya Docker Engine + Compose v2 ve ilk build için internet bağlantısı gerekir. Docker kurulumu için ayrıca .NET SDK, Node.js, PostgreSQL veya RabbitMQ kurulması gerekmez.

Repository'yi klonladıktan sonra ana dizinde `.env.example` dosyasını `.env` olarak kopyalayın:

```powershell
Copy-Item .env.example .env
```

Bash alternatifi: `cp .env.example .env`.

`.env` dosyasını kendi değerlerinizle doldurun:

```dotenv
POSTGRES_PASSWORD=CHANGE_ME
RABBITMQ_PASSWORD=CHANGE_ME
API_KEY=CHANGE_ME_WITH_64_HEX_CHARACTERS
```

Örnek değerleri doğrudan kullanmayın. Demo kurulumu için güvenli rastgele alfanümerik parolalar, bağlantı dizesi ve `.env` ayrıştırma sorunlarını önler. API Key 64 hexadecimal karakter olmalıdır. PowerShell ile üretmek için:

```powershell
$bytes = New-Object byte[] 32
$rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
$rng.GetBytes($bytes)
$rng.Dispose()
[BitConverter]::ToString($bytes).Replace("-", "").ToLowerInvariant()
```

OpenSSL kurulu bir Bash ortamında `openssl rand -hex 32` alternatifi kullanılabilir. Gerçek secret değerlerini Git'e eklemeyin.

### 2. Tüm sistemi çalıştırın

```bash
docker compose up -d --build
docker compose ps -a
```

PostgreSQL ve RabbitMQ `healthy`, API, Worker ve Frontend `Up` olmalıdır. Tek seferlik `migrator` ve `rabbitmq-init` servislerinin `Exited (0)` durumunda kapanması beklenir. Veritabanı migration'ları ve RabbitMQ dead-letter policy otomatik uygulanır.

### 3. Yönetim panelini açın

| Servis | Adres |
|---|---|
| React yönetim paneli | http://localhost:5173 |
| REST API | http://localhost:5080 |
| RabbitMQ Management | http://localhost:15672 |
| PostgreSQL | localhost:5432 |
| RabbitMQ AMQP | localhost:5672 |

Frontend'e `.env` dosyasındaki API Key ile giriş yapın. RabbitMQ Management kullanıcı adı `cdip_user`, parola `RABBITMQ_PASSWORD` değeridir. Portların başka uygulamalar tarafından kullanılmadığından emin olun.

### 4. Örnek CSV ile deneyin

[`samples/customers-10000.csv`](samples/customers-10000.csv) dosyasını Dashboard üzerinden yükleyin. Boş veritabanında beklenen sonuç:

| Metrik | Değer |
|---|---:|
| Toplam | 10.000 |
| Başarılı | 8.500 |
| Hatalı | 1.000 |
| Mükerrer | 500 |
| Durum | `PartiallyCompleted` |
| İlerleme | %100 |

İşlem detayında hataları filtreleyebilir ve 1.500 mantıksal hata kaydı içeren CSV raporunu indirebilirsiniz. Aynı dosyanın tekrar yüklenmesi yeni bir ImportJob oluşturmaz.

### 5. Sistemi durdurun

```bash
docker compose down
```

Named volume'lar korunur. `docker compose up -d` ile tekrar çalıştırabilirsiniz.

> `docker compose down -v` veritabanı, mesaj kuyruğu ve CSV storage volume'larını siler. Yalnızca bilinçli bir veri sıfırlama işlemi için kullanılmalıdır.

## Mimari

```mermaid
flowchart LR
    UI[React / Nginx] --> API[CDIP.Api]
    API --> FS[(Shared CSV Storage)]
    API --> DB[(PostgreSQL)]
    DB --> O[Outbox Dispatcher]
    O --> MQ[RabbitMQ]
    MQ --> W[CDIP.Worker]
    FS --> W
    W --> V[Streaming / Validation / Batch]
    V --> S[Temporary Staging / Binary COPY]
    S --> DB
```

API, ImportJob ve OutboxMessage kayıtlarını aynı transaction içinde oluşturur. Worker içindeki Outbox Dispatcher mesajı RabbitMQ'ya yayınlar. Consumer, CSV'yi streaming olarak okur ve batch'ler halinde işler. Müşteri kayıtları, hata kayıtları, sayaçlar ve checkpoint her batch için aynı transaction içinde kalıcı hale getirilir. Mesajlar en az bir kez teslim edilebilir; idempotency, lease/fencing ve checkpoint tekrar teslimat ve kesinti durumlarında veri bütünlüğünü korumak için kullanılır.

| Bileşen | Teknoloji |
|---|---|
| Backend | .NET 10 / ASP.NET Core Web API |
| Background processing | .NET Worker Service |
| Mimari | Clean Architecture |
| Message broker | RabbitMQ |
| Database | PostgreSQL 17 |
| Data access | EF Core, Npgsql, Binary COPY |
| CSV | CsvHelper |
| Frontend | React, TypeScript, Vite, CSS |
| Test | xUnit, NSubstitute, Testcontainers |
| Logging | Microsoft.Extensions.Logging |
| Deployment | Docker Compose, Nginx |

### Repository yapısı

```text
CDIP/
├── src/
│   ├── CDIP.Api/
│   ├── CDIP.Application/
│   ├── CDIP.Domain/
│   ├── CDIP.Infrastructure/
│   └── CDIP.Worker/
├── tests/
├── frontend/
├── docker/rabbitmq/
├── samples/
├── scripts/
├── docs/adr/
├── CDIP.sln
├── .env.example
├── docker-compose.yml
└── docker-compose.dev.yml
```

## CSV veri modeli

UTF-8 ve virgül ayracı kullanılır. Sekiz kolon başlığının tamamı bulunmalıdır; opsiyonel değerler boş bırakılabilir.

```csv
Customer ID,First Name,Last Name,National ID,Email,Phone,Birth Date,Created Date
```

| Alan | Zorunlu | Kural |
|---|:---:|---|
| Customer ID | Evet | Maks. 50 karakter; global unique |
| First Name | Evet | Maks. 100 karakter |
| Last Name | Evet | Maks. 100 karakter |
| National ID | Evet | 11 ASCII rakam, TCKN checksum; global unique |
| Email | Evet | Maks. 254 karakter, format kontrolü, trim ve domain lowercase; global unique |
| Phone | Hayır | Türkiye numarası, +90 normalizasyonu |
| Birth Date | Hayır | `yyyy-MM-dd`, gelecekte olamaz |
| Created Date | Evet | `yyyy-MM-dd` veya zaman dilimi içeren ISO 8601; UTC saklanır |

TCKN checksum kontrolü kimliğin gerçek bir kişiye ait olduğunu kanıtlamaz. Testlerde yalnızca sentetik veri kullanılmalıdır.

## REST API

Temel adres: `http://localhost:5080`. Bütün API isteklerinde `X-Api-Key` header'ı gönderilir.

| Method | Endpoint | Açıklama |
|---|---|---|
| POST | `/api/imports` | Multipart CSV yükleme (`file`) |
| GET | `/api/imports` | Import geçmişi, pagination ve durum filtresi |
| GET | `/api/imports/{id}` | İşlem detayı ve ilerleme |
| GET | `/api/imports/{id}/errors` | Sayfalı hata listesi, hata türü filtresi |
| GET | `/api/imports/{id}/errors/export` | CSV hata raporu |
| GET | `/api/imports/summary` | Sistem genelindeki istatistikler |

Yeni yükleme `202 Accepted`, aynı içerikli dosyanın tekrar yüklenmesi `200 OK` döndürür.

| Durum | Açıklama |
|---|---|
| `Pending` | Dosya kabul edildi, bekliyor |
| `Processing` | İşleniyor veya recovery sürecinde |
| `Completed` | Tüm kayıtlar başarılı |
| `PartiallyCompleted` | Tüm kayıtlar değerlendirildi; hatalı veya mükerrer kayıt var |
| `Failed` | İşlem tamamlanamadı |

İlerleme batch commit'leri üzerinden güncellenir. Toplam kayıt sayısı bilinmiyorsa ilerleme `null` olabilir. Nihai durum `Status` üzerinden takip edilir.

## Performans ve dayanıklılık

1–2 Aralık 2026 tarihlerindeki yerel ölçümler:

| Senaryo | Sonuç |
|---|---|
| Tek CSV, 1.000.000 kayıt (850.000 başarılı, 100.000 hatalı, 50.000 mükerrer) | 13,753 sn; ~72.712 kayıt/sn |
| İki eşzamanlı CSV, toplam 1.000.000 geçerli kayıt | 10,727 sn toplam işlem penceresi; ~93.223 kayıt/sn |
| İki Consumer ile gözlemlenen Worker Working Set | 175,44 MiB |
| 150.000 hata kaydının CSV export'u | Postman: 980 ms, 40,62 MB |
| Worker crash & recovery, 1.000.000 geçerli kayıt | 55.000 kayıt ve 11 batch korundu; 200 batch ile tamamlandı; 0 hata, 0 mükerrer |
| Docker uçtan uca testi, 10.000 kayıt | 0,368 sn; 8.500 başarılı, 1.000 hatalı, 500 mükerrer |

**Test ortamı:** AMD Ryzen 7 9800X3D, 32 GB RAM (sistem raporu: 31,66 GiB), Lexar SSD NQ790 2 TB NVMe, Windows, Docker Desktop / WSL2.

Import süreleri StartedAt–CompletedAt aralığına dayanır; HTTP upload ve başlangıçtaki kuyruk beklemesi dahil değildir. Recovery süresi kesinti dahil 192,775 saniyedir. Bellek değeri 250 ms aralıklarla örneklenen Worker process Working Set ölçümüdür; tüm sistemin bellek tüketimi veya kesin tepe değer değildir. Tek dosya ve paralel testlerin veri dağılımları farklıdır; performans farkı yalnızca paralelliğe atfedilemez. Sonuçlar garanti edilen SLA değildir.

## Testler

Yerel testler için .NET 10 SDK ve Docker gerekir:

```bash
dotnet build CDIP.sln
dotnet test CDIP.sln
```

Domain ve Application unit testleri ile PostgreSQL ve RabbitMQ integration testleri bulunur. Gerçek ortamda Worker zorla sonlandırma, checkpoint recovery, paralel import, dosya idempotency ve Docker veri kalıcılığı senaryoları da doğrulanmıştır.

## Güvenlik ve kapsam

- API Key erişim kontrolü tek operatörlü demo ortamına yöneliktir; kullanıcı bazlı yetkilendirme veya multi-tenant izolasyon sağlamaz.
- Yerel HTTP kurulumu internete doğrudan açılmamalıdır; production ortamında HTTPS ve uygun kimlik/erişim yönetimi gerekir.
- Hata raporları hassas müşteri verilerini içerebilir. CSV formula injection riskini azaltmak için export alanları kaçışlanır ve riskli metinler işaretlenir; bu tüm elektronik tablo uygulamalarında mutlak koruma değildir.
- Docker kurulumu ortak named volume kullanır. Çok sunuculu dağıtımda ortak veya nesne depolama çözümü gerekir.
- Orphan file cleanup script'i yerel geliştirme ortamı içindir; tüm API ve Worker instance'ları durdurulduğunda çalıştırılmalıdır.
- Müşteri CRUD, import iptali ve kullanıcı/rol yönetimi bu sürümün kapsamı dışındadır.

## Dokümantasyon

| Doküman | İçerik |
|---|---|
| [GETTING_STARTED.md](docs/GETTING_STARTED.md) | Docker ve manuel geliştirme kurulumu |
| [ARCHITECTURE.md](docs/ARCHITECTURE.md) | Mimari, veri modeli, akışlar ve tasarım kararları |
| [API_REFERENCE.md](docs/API_REFERENCE.md) | Endpoint'ler ve request/response örnekleri |
| [PERFORMANCE_REPORT.md](docs/PERFORMANCE_REPORT.md) | Test koşulları, performans ve recovery sonuçları |
| [REQUIREMENTS.md](docs/REQUIREMENTS.md) | İlk gereksinim ve tasarım dokümanı (tarihsel referans) |
| [ADR kayıtları](docs/adr/) | 13 mimari karar ve gerekçeleri |

---

CDIP, yüksek hacimli CSV import gereksinimlerine yönelik teknik mülakat projesi olarak geliştirilmiştir. Temel hedef performans, veri bütünlüğü, hata toleransı ve sürdürülebilir mimariyi birlikte sağlamaktır.
