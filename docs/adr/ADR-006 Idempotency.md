# ADR-006 — Idempotency

## Durum

Accepted

## Tarih

2026-12-02

## Bağlam

CSV dosyalarının tekrar yüklenmesi, RabbitMQ mesajlarının yeniden teslim edilmesi ve Worker kesintileri aynı verinin birden fazla kez işlenmesine neden olabilir.

Müşteri kayıtlarının, import sayaçlarının ve hata kayıtlarının tutarlılığını korumak için farklı seviyelerde idempotency mekanizmalarına ihtiyaç duyulmaktadır.

## Karar

Dosya, mesaj, batch ve müşteri seviyelerinde idempotency uygulanmasına karar verilmiştir.

### Dosya seviyesinde

- CSV içeriği için SHA-256 hash hesaplanır.
- FileHash üzerinde PostgreSQL UNIQUE index kullanılır.
- Dosya adı idempotency kontrolünde dikkate alınmaz.
- Aynı içeriğin tekrar yüklenmesi durumunda mevcut ImportJob döndürülür.
- Yeni ImportJob veya OutboxMessage oluşturulmaz.
- Eşzamanlı yüklemelerden kaynaklanan FileHash UNIQUE ihlalleri kontrollü şekilde yönetilir.
- Gereksiz oluşturulan dosya silinmeye çalışılır.
- Yeni import taleplerinde HTTP 202, tekrarlanan yüklemelerde HTTP 200 döndürülür.
- Mevcut tek kapsamlı sistemde aynı dosya içeriği tüm import durumlarında aynı ImportJob ile ilişkilendirilir.

### Mesaj seviyesinde

- Terminal durumdaki ImportJob tekrar işlenmez.
- Worker lease ve fencing mekanizması eşzamanlı işleme kontrolü sağlar.
- RabbitMQ at-least-once teslimat modeli kullanılır.

### Batch seviyesinde

- ImportJobId ve BatchNumber üzerinde UNIQUE index kullanılır.
- Daha önce commit edilmiş batch tekrar yazılmaz.
- Checkpoint ve import sayaçları aynı transaction içerisinde güncellenir.

### Müşteri seviyesinde

- CustomerId, NationalId ve Email alanlarında UNIQUE index kullanılır.
- ON CONFLICT DO NOTHING ile mükerrer müşteri kayıtları engellenir.
- Mükerrer satırlar ImportError olarak raporlanır.
- Mevcut müşteri kayıtları güncellenmez.

## Alternatifler

- Dosya adı üzerinden kontrol: Dosya ismi değiştirilebildiği için tercih edilmemiştir.
- Yalnızca uygulama seviyesinde kontrol: Eşzamanlı isteklerde race condition oluşturabileceği için yeterli görülmemiştir.
- SHA-256 ve veritabanı UNIQUE index: Veri bütünlüğü ve eşzamanlılık güvenliği nedeniyle tercih edilmiştir.

## Sonuçlar

- Gereksiz CSV işleme maliyeti önlenir.
- Mükerrer ImportJob ve Outbox kayıtları engellenir.
- RabbitMQ yeniden teslimatları güvenli şekilde karşılanabilir.
- Batch checkpoint ve müşteri tutarlılığı korunur.
- Dosya hash hesaplama maliyeti devam eder.
- İçeriği farklı ancak aynı müşterileri içeren dosyalar yeni import oluşturabilir.
- Başarısız import işlemlerinin yeniden başlatılması için ayrı bir retry politikası gereklidir.
- Gereksiz dosyaların silinemediği durumlar için orphan file temizleme politikası gereklidir.

## İlgili ADR Kayıtları

- ADR-002 — RabbitMQ
- ADR-004 — Batch Processing
- ADR-007 — Transaction Management
- ADR-011 — Transactional Outbox
- ADR-012 — Checkpoint & Recovery