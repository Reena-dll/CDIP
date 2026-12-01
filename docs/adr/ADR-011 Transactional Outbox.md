# ADR-011 — Transactional Outbox

## Durum

Accepted

## Tarih

2026-12-01

## Bağlam (Context)

CDIP sisteminde kullanıcı tarafından yüklenen CSV dosyalarının arka planda işlenmesi için RabbitMQ kullanılmaktadır.

CSV yükleme işlemi sırasında PostgreSQL üzerinde ImportJob kaydı oluşturulması ve ilgili işleme mesajının RabbitMQ'ya gönderilmesi gerekmektedir.

Veritabanı kaydı ve mesaj yayınlama işleminin birbirinden bağımsız gerçekleştirilmesi aşağıdaki problemlere neden olabilir:

- ImportJob oluşturulduktan sonra RabbitMQ mesajının gönderilememesi.
- Mesaj gönderildiği halde ImportJob kaydının oluşturulamaması.
- RabbitMQ bağlantı problemleri nedeniyle işleme taleplerinin kaybolması.
- API'nin RabbitMQ erişilebilirliğine bağımlı hale gelmesi.

Bu problemlerin önüne geçmek ve veri tutarlılığını sağlamak için güvenilir bir mesaj yayınlama mekanizmasına ihtiyaç duyulmaktadır.

## Karar (Decision)

Transactional Outbox Pattern kullanılmasına karar verilmiştir.

ImportJob ve OutboxMessage kayıtları PostgreSQL üzerinde aynı transaction içerisinde oluşturulacaktır.

Mesajların RabbitMQ'ya yayınlanması, API'den bağımsız olarak CDIP.Worker uygulaması içerisinde çalışan OutboxDispatchWorker tarafından gerçekleştirilecektir.

### Uygulama detayları

- ImportJob ve OutboxMessage kayıtları tek SaveChangesAsync çağrısı ile atomik olarak oluşturulur.
- Outbox mesajları outbox_messages tablosunda saklanır.
- Mesaj içeriğinde yalnızca ImportJobId bilgisi taşınır.
- OutboxDispatcher, yayınlanmayı bekleyen mesajları periyodik olarak kontrol eder.
- Eşzamanlı Dispatcher instance'ları arasındaki erişim PostgreSQL FOR UPDATE SKIP LOCKED mekanizması ile yönetilir.
- Her mesaj ayrı bir transaction kapsamında işlenir.
- RabbitMQ Publisher Confirm mekanizması kullanılır.
- Mesajın başarıyla yayınlanması doğrulandıktan sonra PublishedAt alanı güncellenir.
- Başarısız yayınlama girişimlerinde RetryCount, NextRetryAt ve LastError alanları güncellenir.
- Exponential Backoff ile 5 saniyeden başlayan ve maksimum 300 saniyeye ulaşan retry mekanizması uygulanır.
- Bekleyen mesajların sorgulanması için Partial Index kullanılır.
- Mesaj teslimat modeli At-least-once olarak belirlenmiştir.
- Tekrarlanan mesajların güvenli şekilde işlenmesi Consumer tarafında idempotency mekanizması ile sağlanacaktır.

## Değerlendirilen Alternatifler

### 1. Doğrudan RabbitMQ Publish

ImportJob oluşturulduktan hemen sonra RabbitMQ'ya mesaj gönderilmesi.

Veritabanı ve mesajlaşma işlemleri arasındaki tutarlılık garanti edilemediği için tercih edilmemiştir.

### 2. Distributed Transaction

PostgreSQL ve mesajlaşma altyapısının dağıtık transaction içerisinde yönetilmesi.

Altyapı karmaşıklığı ve sistem bileşenleri arasındaki bağımlılığı artırması nedeniyle tercih edilmemiştir.

### 3. Transactional Outbox

Veritabanı kaydı ile mesaj kaydının aynı transaction içerisinde oluşturulması ve mesajın daha sonra bağımsız olarak yayınlanması.

Güvenilirlik, veri tutarlılığı ve uygulanabilirlik açısından tercih edilmiştir.

## Sonuçlar (Consequences)

### Avantajlar

- ImportJob ve OutboxMessage kayıtları arasında atomik tutarlılık sağlanır.
- RabbitMQ geçici olarak erişilemez durumda olsa bile import talepleri saklanabilir.
- API, RabbitMQ bağlantısından bağımsız çalışabilir.
- Başarısız mesaj yayınlama işlemleri otomatik olarak tekrar denenebilir.
- Birden fazla Dispatcher instance'ı güvenli şekilde çalışabilir.
- Mesaj yayınlama durumları veritabanı üzerinden takip edilebilir.

### Dezavantajlar

- Ek bir veritabanı tablosu ve arka plan servisi gerektirir.
- Mesajların yayınlanmasında polling kaynaklı gecikme oluşabilir.
- Mesaj yayınlanırken veritabanı transaction'ı açık tutulur.
- RabbitMQ onayı ile veritabanı commit işlemi arasında oluşabilecek kesintiler nedeniyle aynı mesaj birden fazla kez yayınlanabilir.
- Consumer tarafında idempotency mekanizması gerektirir.
- Yayınlanmış Outbox kayıtları için veri saklama ve temizleme politikası gerektirir.

## Doğrulama (Validation)

PostgreSQL ve RabbitMQ Testcontainers kullanılarak aşağıdaki senaryolar doğrulanmıştır:

- Kilitlenmiş Outbox mesajlarının atlanması.
- Başarısız yayınlama girişimlerinin retry bilgilerine yansıması.
- Retry zamanı gelmeden mesajın tekrar yayınlanmaması.
- Mesajın gerçek RabbitMQ kuyruğuna gönderilmesi.
- JSON mesaj içeriğinin doğrulanması.
- Başarılı mesajın PublishedAt alanının güncellenmesi.
- Yayınlanmış mesajın normal çalışma koşullarında tekrar gönderilmemesi.

## İlgili ADR Kayıtları

- ADR-002 — RabbitMQ
- ADR-006 — Idempotency
- ADR-007 — Transaction Management
- ADR-008 — Retry & Fault Tolerance
- ADR-010 — Parallel Processing
- ADR-012 — Checkpoint & Recovery
