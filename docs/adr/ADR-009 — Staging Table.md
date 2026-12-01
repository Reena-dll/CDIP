# ADR-009 — Staging Table

## Durum

Accepted

## Tarih

2026-12-01

## Bağlam

Doğrudan customers tablosuna gerçekleştirilen COPY işlemlerinde benzersizlik ihlalleri bütün toplu aktarımın başarısız olmasına neden olabilir.

Geçerli müşteri kayıtlarının aktarılması ve mükerrer kayıtların ayrı şekilde raporlanması gerekmektedir.

## Karar

Her batch transaction'ı için PostgreSQL geçici staging tablosu kullanılmasına karar verilmiştir.

- staging_customers tablosu TEMP TABLE olarak oluşturulur.
- Kolon yapısı customers tablosundan LIKE kullanılarak alınır.
- UNIQUE indeksleri staging tablosuna kopyalanmaz.
- CSV satır numarası için row_number alanı eklenir.
- Geçerli müşteri adayları Binary COPY ile staging tablosuna aktarılır.
- INSERT SELECT ve ON CONFLICT DO NOTHING kullanılarak müşteriler ana tabloya taşınır.
- Eklenmeyen kayıtlar tespit edilerek duplicate hata kayıtları oluşturulur.
- Mevcut müşteri kayıtları güncellenmez.
- ON COMMIT DROP ile staging tablosu otomatik kaldırılır.
- Geçici tablo her veritabanı oturumuna özeldir.

## Alternatifler

- Doğrudan customers tablosuna COPY: Benzersizlik ihlalleri nedeniyle tercih edilmemiştir.
- Kalıcı staging tablosu: Ek temizleme ve import izolasyonu gerektirdiğinden tercih edilmemiştir.

## Sonuçlar

- Duplicate kayıtların toplu olarak yönetilmesi.
- Farklı import işlemlerinin staging verilerinin birbirinden izole edilmesi.
- Kalıcı staging temizliği gerektirmemesi.
- Her batch için geçici tablo oluşturma maliyeti.
- Eşzamanlı UNIQUE index çatışmalarında transaction retry mekanizması gerekliliği.

## İlgili ADR Kayıtları

- ADR-004 — Batch Processing
- ADR-005 — PostgreSQL COPY / Npgsql
- ADR-006 — Idempotency
- ADR-007 — Transaction Management
- ADR-010 — Parallel Processing