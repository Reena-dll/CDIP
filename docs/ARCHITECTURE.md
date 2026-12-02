# CDIP — Mimari Tasarım

**Sürüm:** 1.0 · **Tarih:** 2 Aralık 2026 · **Kapsam:** teslim edilen tek operatörlü CSV import uygulaması

Bu doküman, uygulamanın çalışma zamanı mimarisini ve temel tasarım kararlarını açıklamaktadır. İlk gereksinim analizi için [REQUIREMENTS.md](REQUIREMENTS.md), kararların gerekçeleri için [ADR kayıtları](adr/), kurulum için [GETTING_STARTED.md](GETTING_STARTED.md) kullanılmalıdır.

## 1. Mimari hedefler ve kapsam

CDIP, tek dosyada en fazla 1.000.000 müşteri kaydını işler. API'nin görevi dosyayı kabul etmek ve sorgu sunmaktır; uzun süreli aktarım, ayrı Worker process'inde gerçekleşir. Hedefler sınırlı bellek tüketimi, kontrollü paralellik, veri bütünlüğü, tekrarlanabilir işlemler ve kesinti sonrası devam edebilmektir.

- Maksimum yükleme boyutu: 512 MiB; CSV UTF-8 ve virgül ayracı.
- Batch boyutu: 5.000 mantıksal kayıt; varsayılan Consumer sayısı: 2 (instance başına 1–8).
- Geçerli kayıtlar insert edilir, mevcut müşteriler güncellenmez. Hatalı veya mükerrer kayıtlar ayrı raporlanır.
- Tarayıcı kapandıktan sonra, sunucu bileşenleri çalışmaya devam ettiği sürece kabul edilmiş import devam eder. Sunucu kapatılırsa yeniden başlatma ve recovery gerekir.

## 2. Çalışma zamanı mimarisi

![CDIP çalışma zamanı mimarisi](diagrams/system-context.png)

| Bileşen | Sorumluluk |
|---|---|
| React + TypeScript | Yükleme, dashboard, import geçmişi ve detay ekranı; API Key ile erişim ve polling. |
| Nginx | Statik frontend yayını ve `/api/` reverse proxy; Docker içinde aynı origin erişimi. |
| CDIP.Api | Multipart upload, storage, ImportJob/Outbox oluşturma ve raporlama endpoint'leri. |
| CDIP.Worker | Outbox yayını, RabbitMQ mesaj tüketimi, CSV işleme ve recovery. |
| PostgreSQL | Müşteriler, durum sayaçları, hata kayıtları, checkpoint, lease ve outbox. |
| RabbitMQ | Dayanıklı kuyruk ve asenkron mesaj teslimi. |
| Ortak storage | API'nin yazdığı ve Worker'ın okuduğu CSV dosyaları. |

API ve Worker ayrı process ve container olarak çalışır. API doğrudan RabbitMQ'ya mesaj yayınlamaz; outbox üzerinden iş oluşturur. Worker hem outbox dispatcher hem import consumer barındırır. Bu nedenle Worker kapalıyken API upload kabul edebilir; iş `Pending` kalır.

## 3. Clean Architecture ve proje bağımlılıkları

![Katman bağımlılıkları](diagrams/layer-dependencies.png)

| Proje | Görev |
|---|---|
| `CDIP.Domain` | ImportJob, Customer, ImportError, value object'ler, enum'lar ve invariant'lar; altyapıdan bağımsız iş kuralları. |
| `CDIP.Application` | Import oluşturma/işleme use case'leri, validasyon koordinasyonu, DTO'lar, persistence/storage/CSV portları. |
| `CDIP.Infrastructure` | EF Core DbContext ve migration, Npgsql COPY, persistence servisleri, RabbitMQ, CsvHelper ve yerel dosya storage implementasyonları. |
| `CDIP.Api` | Controller, middleware, HTTP sözleşmesi ve DI composition root. |
| `CDIP.Worker` | BackgroundService, consumer concurrency, mesaj başına DI scope ve DI composition root. |

Oklar katmanların mantıksal bağımlılık yönünü gösterir. Domain dış teknolojileri bilmez. Application arayüzleri tanımlar, Infrastructure bunları uygular. API ve Worker yalnızca gerekli somut altyapıyı DI üzerinden bağlar. Her teslimat bağımsız scope, her batch bağımsız DbContext/transaction kullanır. Aynı DbContext paralel görevler arasında paylaşılmaz.

## 4. Dosya kabulü ve Transactional Outbox

1. API, tek bir `.csv` dosyasının kabul koşullarını ve boyut sınırını kontrol eder. ASP.NET Core multipart buffering kullanır; yükleme akışının tamamının doğrudan HTTP stream üzerinden işlendiği iddia edilmez.
2. Dosya, geçici dosyaya akış halinde kaydedilirken SHA-256 hesaplanır. Başarılı yazma sonrasında benzersiz storage key ile kalıcı dosyaya taşınır.
3. Aynı hash'e sahip ImportJob varsa mevcut iş döndürülür. Bu çağrı için üretilmiş gereksiz dosya temizlenmeye çalışılır.
4. Yeni iş için PostgreSQL sequence üzerinden `IMP-yyyyMMdd-NNNNNN` işlem numarası, UUID v7 teknik kimlik ve `Pending` ImportJob üretilir.
5. ImportJob ile `ImportRequested` OutboxMessage aynı DB transaction'ı içinde kaydedilir. Mesaj payload'ı yalnızca `importJobId` içerir.
6. API `202 Accepted` döndürür (aynı içerikli upload için `200 OK`).
7. Worker içindeki dispatcher uygun outbox satırını `FOR UPDATE SKIP LOCKED` ile alır. Publisher confirm sonrasında yayınlanmış olarak işaretler; hata halinde tekrar deneme zamanını günceller.

**Neden outbox?** PostgreSQL commit'i ile RabbitMQ publish'i iki farklı sistem işlemidir. API doğrudan publish etse, iki işlem arasındaki kesinti kayıp işe neden olabilir. Outbox bu ayrımı kalıcı hale getirir. Ancak publish başarılı olup outbox commit'i başarısız olursa aynı mesaj yeniden yayınlanabilir. Tasarım exactly-once mesaj teslimi vaat etmez; tekrar teslimata dayanıklıdır.

Dosya storage ve DB tek distributed transaction içerisinde değildir. Belirsiz DB commit sonucunda dosyayı hemen silmemek tercih edilir; sahipsiz dosyalar kontrollü bakım ile temizlenir.

## 5. CSV işleme ve validasyon

Worker önce job lease'ini edinir ve storage'daki dosya hash'ini doğrular. CSV preflight geçişi, header/encoding/yapısal kontrolleri ve toplam mantıksal kayıt sayısını belirler. Dosya tekrar başa alınır; daha önce commit edilmiş mantıksal satırlar okunup atlanır. Ardından satır bazlı validasyon ve batch işleme yapılır.

Bu yaklaşım, dosyanın tamamını RAM'e almadan toplam kayıt sayısını işlem öncesinde bilmeyi sağlar. Bunun karşılığında hash, preflight ve gerçek işleme için birden fazla dosya okuma geçişi gerekir. Resume, fiziksel byte offset değil mantıksal kayıt checkpoint'i üzerinden çalışır.

| Alan | İş kuralı |
|---|---|
| Customer ID | Zorunlu, string, en fazla 50 karakter, benzersiz. |
| First Name / Last Name | Zorunlu, her biri en fazla 100 karakter. |
| National ID | 11 ASCII rakam, ilk hane sıfır değil, TCKN checksum, benzersiz. |
| Email | Zorunlu, format kontrolü, trim ve domain lowercase, maksimum 254 karakter, benzersiz. |
| Phone | Opsiyonel, Türkiye numarası, `+90` normalizasyonu. |
| Birth Date | Opsiyonel, `yyyy-MM-dd`, gelecekte olamaz. |
| Created Date | Zorunlu, `yyyy-MM-dd` veya zaman dilimi içeren ISO tarih/saat, UTC; gelecekte veya doğumdan önce olamaz. |

Sekiz header alanı gereklidir; opsiyonel olan kolon değil, kolonun değeridir. Header sırası bağımsızdır, bilinmeyen veya tekrarlı header kabul edilmez. Boş satırlar kayıt sayımına dahil edilmez. Header-only dosya ve okunamayan/bozuk CSV gibi yapısal problemler job seviyesinde hata oluşturabilir; yanlış kolon sayısı gibi satır seviyesinde ayrıştırılabilen hatalar ilgili kayda yazılır. Tek alan boyutu sınırı 64 KiB düzeyindedir (parser ayarı); dosya boyutu ayrıca sınırlandırılır.

Her satır yalnızca bir sonuç kategorisine girer. Birden fazla validasyon hatası tek `ImportError` içinde `details` dizisi olarak tutulur. Validasyon geçmeyen satır duplicate aşamasına gönderilmez. TCKN kontrolü gerçek kimlik doğrulaması, telefon kontrolü numara sahipliği doğrulaması değildir.

## 6. Batch transaction, Binary COPY ve staging

![Batch transaction ve recovery](diagrams/batch-recovery.png)

Batch işleminin transaction sınırı:

1. ImportJob satırı kilitlenir; lease token ve beklenen batch sırası kontrol edilir. Daha önce commit edilmiş batch varsa checkpoint kontrol edilir.
2. `staging_customers` geçici tablosu transaction/connection kapsamında oluşturulur (`ON COMMIT DROP`).
3. Geçerli aday kayıtlar Npgsql Binary COPY ile staging'e aktarılır.
4. Merkezi `customers` tablosuna satır sırasına göre `INSERT ... ON CONFLICT DO NOTHING RETURNING id` uygulanır. Benzersiz indeksler son savunma hattıdır; daha önce var olan kayıtlar değiştirilmez.
5. Insert edilmeyen geçerli adaylar için duplicate detayları, geçersiz satırlar için validation detayları hazırlanır; hata kayıtları yazılır.
6. ImportJob sayaçları, `import_batches` checkpoint kaydı ve lease yenilemesi aynı transaction içinde kaydedilir.
7. Commit tamamlanır. Hata olursa mevcut batch rollback olur; önceki başarılı batch'ler korunur.

**Neden 5.000?** Streaming'in küçük bellek ayak izini korurken tek tek INSERT round-trip maliyetini düşürmek için seçilmiş dengeli bir başlangıç değeridir. Farklı batch boyutları için kontrollü karşılaştırma yapılmadığından matematiksel olarak optimum olduğu söylenemez.

**Neden staging + COPY?** EF Core entity tracking ile tek tek insert yerine toplu transfer; staging üzerinden conflict yönetimi ve detaylı hata raporlama. EF Core iş durumları, migration ve sorgular için kullanılmaya devam eder.

## 7. Idempotency ve eşzamanlılık

| Seviye | Koruma |
|---|---|
| Dosya | SHA-256 içerik hash'i, `import_jobs.file_hash` UNIQUE; byte olarak aynı dosya aynı işi döndürür. |
| Mesaj | Terminal job tekrar teslim edildiğinde yeniden işlenmez; aktif job lease ile korunur. |
| Batch | `(import_job_id, batch_number)` UNIQUE ve kalıcı checkpoint. |
| Müşteri | `customer_id`, `national_id`, `email` için ayrı UNIQUE indeksler. |
| Hata | `(import_job_id, row_number)` UNIQUE. |

Aynı içerikli başarısız job tekrar upload edildiğinde de mevcut job döndürülür; ayrı yeniden başlatma/iptal endpoint'i bu sürümde yoktur. Farklı byte içeriği aynı müşterileri içerirse yeni job oluşturulabilir ancak müşteri benzersizlik kuralları geçerlidir.

`ImportProcessing:ConsumerCount` (Docker'da `ImportProcessing__ConsumerCount`) değerine göre bir Worker process içinde bağımsız tüketici oturumları açılır. Her oturum kendi connection/channel'ına ve `prefetch=1` ayarına sahiptir. Dosya seviyesinde paralellik vardır; aynı dosyadaki batch'ler sıralı işlenir. Varsayılan 2 Consumer ile iki 500.000 kayıtlık dosyanın gerçek zaman aralıkları örtüşerek tamamlandığı doğrulanmıştır. Farklı dosyalar arasında aynı müşteri için ilk başarılı insert kazanır; global dosya önceliği garanti edilmez.

## 8. Retry, lease ve recovery

- RabbitMQ durable queue, persistent mesaj ve publisher confirm kullanılır. Başarılı publish sonrası DB güncelleme kesintileri nedeniyle at-least-once semantiği kabul edilir.
- Outbox dispatcher bekleyen mesajlar için artan gecikme ile tekrar dener (5 saniyeden 300 saniyeye kadar); ulaşılabilirlik geri gelene dek yayın denemeleri sürebilir.
- Consumer geçerli mesajı işler, handler başarıyla dönünce ACK verir. Batch bazında RabbitMQ ACK verilmez; batch commit'leri DB checkpoint'idir. Geçersiz mesaj `reject/requeue=false` ile DLQ'ya yönlendirilir.
- Lease süresi 2 dakika; işleme sırasında heartbeat ve batch commit ile yenilenir. Lease edinme/yenileme DB saatine ve token'a dayanır. Eski token ile yapılan güncellemeler reddedilir (fencing).
- Kayda alınabilen işleme başarısızlıkları job bazında en fazla 5 denemeye kadar izlenir. Limit dolduğunda job `Failed` olarak kalıcılaştırılır. Lease contention veya DB erişimi tamamen kesildiğinde başarısızlık sayacı yazılamayabilir; bu durumlar ayrı bağlantı/redelivery denemeleriyle devam edebilir.
- Kalıcı yapısal CSV hataları job seviyesinde `Failed` olarak ele alınır. Validation/Duplicate satır sonuçları retry sebebi değildir.
- Worker beklenmedik kapanırsa ACK edilmemiş mesaj yeniden teslim edilebilir. Yeni tüketici lease süresi dolduktan sonra kalıcı checkpoint'ten devam eder; ilk committed batch'leri DB'ye tekrar yazmaz.

Bu mekanizma RabbitMQ ve PostgreSQL kalıcı verilerinin korunmasına ve mesajın tekrar teslim edilebilmesine dayanır. Broker mesajının tamamen kaybolması, volume kaybı veya storage bozulması için bağımsız bir reconciliation/backup sistemi bu sürümde yoktur. DLQ classic queue tabanlı olduğundan broker arızaları sırasında mutlak kayıpsız dead-letter transferi iddia edilmez.

## 9. Veri modeli

![Mantıksal veri modeli](diagrams/data-model.png)

Diyagram özet niteliğindedir. Kesin kolon tipleri, indeks isimleri, check constraint'ler ve migration sırası için `CDIP.Infrastructure/Persistence/Migrations` kaynakları esas alınır.

| Tablo | Temel alanlar ve bütünlük |
|---|---|
| `import_jobs` | UUID PK, process_number ve file_hash UNIQUE; file metadata, status, sayaçlar, timestamps, lease_token/lease_expires_at, retry_count/last_processing_error. |
| `import_batches` | UUID PK; job FK, batch_number, satır aralığı, sonuç sayaçları, completed_at; job + batch UNIQUE. |
| `customers` | UUID PK, customer_id varchar(50), national_id varchar(11), email varchar(254) bağımsız UNIQUE; first/last name, phone, birth_date, created_date. |
| `import_errors` | UUID PK, job FK, row_number, customer_id, error_type, original_row_data, details JSONB, created_at; job + row UNIQUE. |
| `outbox_messages` | UUID PK, message_type, payload JSONB, created/published/next_retry timestamps, retry_count ve last_error. Job kimliği payload içindedir; FK ilişkisi varsayılmaz. |
| `staging_customers` | Kalıcı tablo değildir; geçici aday kayıtlar ve row_number, commit'te drop. |

`import_jobs` ile `import_batches` ve `import_errors` arasında 1:N ilişki bulunur. Customer'a job FK eklenmemiştir; merkezi müşteri tablosu global kimlik üzerinden yönetilir. İş numarası PostgreSQL sequence ile üretilir, sequence boşlukları normaldir. UTC zaman saklama ve DateOnly doğum tarihi ayrımı uygulanır.

## 10. Durum makinesi ve raporlama

```mermaid
stateDiagram-v2
    [*] --> Pending
    Pending --> Processing
    Pending --> Failed
    Processing --> Completed
    Processing --> PartiallyCompleted
    Processing --> Failed
    Processing --> Processing: Batch commit / retry / recovery
```

`ProcessedRows = SuccessfulRows + FailedRows + DuplicateRows`. Toplam bilinmiyorken progress `null`, biliniyorsa toplam ve işlenen sayaçlarından hesaplanır. %100 tek başına terminal başarı göstergesi değildir. Tüm kayıtlar değerlendirilip en az bir hata veya duplicate varsa `PartiallyCompleted`; tümü başarılıysa `Completed`; giderilemeyen işleme hatası varsa `Failed`. Önceki commit'ler Failed durumunda da kalabilir.

Dashboard özet, history ve detail endpoint'lerini kullanır. Aktif işlerde polling ile güncellenir. Hata listesi DB seviyesinde sayfalanır. CSV export, EF Core `AsAsyncEnumerable` üzerinden HTTP response'a akış halinde yazılır. `Original Row Data` tırnak içinde newline barındırabilir; mantıksal CSV kayıt sayısı fiziksel satır sayısından farklı olabilir. Tarayıcı indirmesi Blob kullanır; sunucunun streaming olması tarayıcının da sabit bellek kullanacağı anlamına gelmez.

## 11. Dağıtım ve güvenlik

| Compose servisi | Rol |
|---|---|
| postgres / rabbitmq | Healthcheck ve named volume ile kalıcı altyapı. |
| migrator | API image, `Database__MigrateOnly=true`; migration sonrası exit 0. |
| rabbitmq-init | Management API üzerinden DLQ policy oluşturur, exit 0. |
| api / worker | Migration, Worker ayrıca DLQ init sonrasında başlar; ortak `/app/storage` volume'u. |
| frontend | Nginx üzerinden React ve API proxy. |

Portlar host loopback'e bağlanır. API ve Worker .NET image'daki non-root kullanıcı ile çalışır. API Key kaynak koda gömülmez; `.env` veya User Secrets ile backend'e verilir. Hassas response'larda `no-store`, frontend origin için CORS ve hata export'unda formül enjeksiyonuna karşı temel escaping uygulanır. Kullanıcı bazlı erişim, TLS, veri şifreleme ve kapsamlı retention politikası production için ayrı çalışmadır. CSV ve hata kayıtları hassas veri olarak ele alınmalıdır; örneklerde sentetik kayıt kullanılmalıdır. Orphan bakım script'i geliştirme ortamı içindir; tüm API/Worker instance'ları kapalıyken kullanılır.

## 12. ADR indeksi

| ADR | Karar | Durum |
|---|---|---|
| 001 | Clean Architecture | Accepted |
| 002 | RabbitMQ | Accepted |
| 003 | Streaming CSV Processing | Accepted |
| 004 | Batch Processing | Accepted |
| 005 | PostgreSQL COPY / Npgsql | Accepted |
| 006 | Idempotency | Accepted |
| 007 | Transaction Management | Accepted |
| 008 | Retry & Fault Tolerance | Accepted |
| 009 | Staging Table | Accepted |
| 010 | Parallel Processing | Accepted |
| 011 | Transactional Outbox | Accepted |
| 012 | Checkpoint & Recovery | Accepted |
| 013 | Identifier Strategy | Accepted |

## 13. Sınırlamalar ve genişletme noktaları

- Tek host named volume; farklı host'larda ölçeklemek için ortak/nesne storage ve uygun ağ altyapısı gerekir.
- Consumer sayısının artırılması throughput'u doğrusal artırmaz; DB, I/O, pool ve CPU kapasitesi ölçülmelidir.
- Offset pagination büyük ofsetlerde maliyetli olabilir; ihtiyaç halinde keyset pagination ve ek indeksler değerlendirilebilir.
- Job sayacı ile sayfalı sorgular ayrı anlarda okunabilir; aktif import sırasında sonuçlar değişebilir.
- Tam dosya transaction'ı yoktur: kalıcı hata sonrasında önceki batch commit'leri geri alınmaz.
- Kullanıcı yönetimi, import iptali, Failed job için manuel replay, otomatik orphan scheduler, çok kiracılı izolasyon ve tam gözlemlenebilirlik altyapısı kapsam dışıdır.

Ölçülmüş sonuçlar için [PERFORMANCE_REPORT.md](PERFORMANCE_REPORT.md), HTTP sözleşmesi için [API_REFERENCE.md](API_REFERENCE.md) kullanın. PNG diyagramların düzenlenebilir Graphviz kaynakları `diagrams/` dizininde yer alır.
