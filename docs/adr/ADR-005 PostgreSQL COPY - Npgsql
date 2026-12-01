# ADR-005 — PostgreSQL COPY / Npgsql

## Durum

Accepted

## Tarih

2026-12-01

## Bağlam

Yüksek hacimli müşteri kayıtlarının klasik EF Core INSERT işlemleriyle veritabanına aktarılması işlem maliyetini ve aktarım süresini artırabilir.

## Karar

Toplu veri aktarımında Npgsql Binary COPY kullanılmasına karar verilmiştir.

- Geçerli müşteri adayları geçici staging tablosuna Binary COPY ile aktarılır.
- Müşteri kayıtları set-based INSERT işlemiyle customers tablosuna taşınır.
- ON CONFLICT DO NOTHING ile benzersizlik ihlalleri yönetilir.
- RETURNING id ile gerçekten eklenen müşteriler belirlenir.
- Validasyon ve duplicate hata kayıtları da Binary COPY ile import_errors tablosuna aktarılır.
- ImportJob ve ImportBatch işlemleri EF Core üzerinden gerçekleştirilir.
- COPY ve EF Core işlemleri aynı PostgreSQL bağlantısını ve transaction'ı kullanır.

## Alternatifler

- EF Core AddRange ve SaveChanges: Büyük hacimli veri aktarımında ek işlem maliyeti nedeniyle ana aktarım yöntemi olarak tercih edilmemiştir.
- Üçüncü taraf Bulk Insert kütüphaneleri: Ek bağımlılık gerektirdiğinden tercih edilmemiştir.

## Sonuçlar

- Düşük veritabanı iletişim maliyeti.
- Yüksek hacimli toplu veri aktarımı.
- SQL ve veri tipi eşleştirmeleri üzerinde doğrudan kontrol.
- PostgreSQL ve Npgsql bağımlılığı.
- Manuel kolon eşleştirmelerinin integration testlerle doğrulanması gerekliliği.

Gerçek aktarım performansı 10.000, 100.000 ve 1.000.000 kayıtlık dosyalarla ölçülecektir.

## İlgili ADR Kayıtları

- ADR-004 — Batch Processing
- ADR-007 — Transaction Management
- ADR-009 — Staging Table