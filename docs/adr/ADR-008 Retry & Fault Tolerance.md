# ADR-008 — Retry & Fault Tolerance

## Durum

Accepted

## Tarih

2026-12-02

## Bağlam

CSV aktarımı sırasında geçici veritabanı hataları, RabbitMQ bağlantı problemleri, geçersiz mesajlar ve Worker kesintileri oluşabilir.

Bu hataların veri kaybına, mükerrer işlemlere veya kontrolsüz retry döngülerine neden olmaması gerekmektedir.

## Karar

Kalıcı retry takibi, manuel acknowledgement ve Dead Letter Queue mekanizmaları kullanılacaktır.

- Outbox yayınlama hatalarında exponential backoff uygulanır.
- Import işleme hataları PostgreSQL üzerinde takip edilir.
- Maksimum başarısız işleme denemesi beş olarak belirlenmiştir.
- RetryCount ve LastProcessingError değerleri kalıcı olarak saklanır.
- Retry işlemleri arasında beş saniye beklenir.
- Retry sınırına ulaşıldığında ImportJob Failed durumuna geçirilir.
- Dosya seviyesindeki kalıcı validasyon hataları yeniden denenmez.
- Satır seviyesindeki validasyon hataları import işlemini durdurmaz.
- Worker lease çatışmaları retry sayacına dahil edilmez.
- Worker kesintilerinde checkpoint üzerinden devam edilir.
- ImportJob kalıcı olarak sonuçlandırıldıktan sonra RabbitMQ ACK gönderilir.
- Geçersiz mesaj formatları Dead Letter Queue üzerinden takip edilir.
- Dead Letter Exchange yapılandırması RabbitMQ Policy ile yönetilir.

## Alternatifler

- Sınırsız retry: Kontrolsüz tekrar işlemleri nedeniyle tercih edilmemiştir.
- Bellek tabanlı retry: Worker yeniden başlatıldığında sayaç kaybolacağı için tercih edilmemiştir.
- Kalıcı retry takibi: Dayanıklılık ve izlenebilirlik nedeniyle tercih edilmiştir.

## Sonuçlar

- İşleme hataları takip edilebilir.
- Geçici hatalarda yeniden işleme desteklenir.
- Başarısız import işlemleri kalıcı olarak sonuçlandırılabilir.
- Tamamlanan batch kayıtları korunur.
- Geçersiz mesajlar ayrı bir kuyrukta incelenebilir.
- PostgreSQL erişilemediğinde retry sayacı güncellenene kadar mesaj yeniden teslim edilebilir.
- Classic queue dead-letter aktarımı mutlak teslimat garantisi sağlamaz.

## İlgili ADR Kayıtları

- ADR-002 — RabbitMQ
- ADR-006 — Idempotency
- ADR-007 — Transaction Management
- ADR-011 — Transactional Outbox
- ADR-012 — Checkpoint & Recovery