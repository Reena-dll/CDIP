# ADR-010 — Parallel Processing

## Durum

Accepted

## Tarih

2026-12-02

## Bağlam

CDIP sisteminin farklı CSV dosyalarını eşzamanlı olarak işleyebilmesi gerekmektedir. Kontrolsüz paralel işlem, yüksek kaynak tüketimine ve veri tutarlılığı problemlerine neden olabilir.

## Karar

Dosya seviyesinde kontrollü paralel işleme uygulanmasına karar verilmiştir.

- Worker uygulaması birden fazla RabbitMQ Consumer çalıştırabilir.
- Consumer sayısı ImportProcessing:ConsumerCount konfigürasyonu üzerinden yönetilir.
- Başlangıç Consumer sayısı ikidir.
- Consumer sayısı instance başına 1 ile 8 arasında sınırlandırılır.
- Her Consumer bağımsız RabbitMQ connection ve channel kullanır.
- Prefetch değeri Consumer başına birdir.
- Her import işlemi bağımsız DI Scope kullanır.
- Her batch bağımsız DbContext ve transaction kullanır.
- Geçici staging tabloları PostgreSQL bağlantısına özeldir.
- Aynı ImportJob üzerinde lease ve fencing mekanizması uygulanır.
- Mükerrer müşteri kayıtları PostgreSQL UNIQUE indeksleriyle engellenir.
- Aynı dosyanın batch'leri sıralı olarak işlenir.
- Worker instance sayısı artırılarak yatay ölçeklendirme desteklenebilir. Çok sunuculu dağıtımlarda ortak dosya depolama gereklidir.

## Alternatifler

- Tek Consumer: Eşzamanlı dosya işleme kapasitesini sınırlandırır.
- Sınırsız paralel işleme: Kaynak tüketiminin kontrol edilmesini zorlaştırır.
- Aynı dosya içerisinde paralel batch işleme: Checkpoint ve sıralama yönetimini karmaşıklaştırır.

Kontrollü dosya seviyesinde paralel işleme tercih edilmiştir.

## Sonuçlar

- Birden fazla dosya eşzamanlı işlenebilir.
- Paralel işlem kapasitesi konfigürasyon üzerinden yönetilebilir.
- Müşteri benzersizliği ve batch tutarlılığı korunur.
- Eşzamanlı dosyalar arasında müşteri ekleme önceliği garanti edilmez.
- Artan Consumer sayısı CPU, RAM, disk ve veritabanı yükünü artırabilir.
- Optimum Consumer sayısı performans testleriyle belirlenmelidir.

## İlgili ADR Kayıtları

- ADR-002 — RabbitMQ
- ADR-004 — Batch Processing
- ADR-006 — Idempotency
- ADR-007 — Transaction Management
- ADR-008 — Retry & Fault Tolerance
- ADR-012 — Checkpoint & Recovery