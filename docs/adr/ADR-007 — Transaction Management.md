# ADR-007 — Transaction Management

## Durum

Accepted

## Tarih

2026-12-01

## Bağlam

CSV aktarımında müşteri kayıtlarının, hata kayıtlarının, import sayaçlarının ve checkpoint bilgilerinin birbirleriyle tutarlı olması gerekmektedir.

## Karar

Transaction sınırları işlem türüne göre belirlenecektir.

- ImportJob ve OutboxMessage aynı transaction içerisinde oluşturulur.
- OutboxDispatcher her mesajı ayrı transaction kapsamında işler.
- Her CSV batch'i bağımsız PostgreSQL transaction'ı kullanır.
- Npgsql Binary COPY ve EF Core aynı bağlantıyı ve transaction'ı paylaşır.
- Müşteri kayıtları, hata kayıtları, sayaçlar ve checkpoint bilgileri atomik olarak kaydedilir.
- ImportJob sahipliği ve lease kontrolü FOR UPDATE kilidi altında gerçekleştirilir.
- Başarısız batch transaction'ı tamamen rollback edilir.
- CSV dosyasının tamamı için tek bir uzun transaction kullanılmaz.

## Alternatifler

- Satır bazlı transaction: Yüksek işlem maliyeti nedeniyle tercih edilmemiştir.
- Dosya bazlı tek transaction: Uzun kilit süreleri ve yüksek rollback maliyeti nedeniyle tercih edilmemiştir.
- Batch bazlı transaction: Kontrollü işlem maliyeti ve recovery desteği nedeniyle tercih edilmiştir.

## Sonuçlar

- Batch seviyesinde atomik veri tutarlılığı.
- Başarısız işlemlerin güvenli şekilde geri alınması.
- Checkpoint üzerinden yeniden işleme desteği.
- Dosyanın tamamı için atomiklik yerine batch seviyesinde atomiklik.
- Eşzamanlı işlemlerde oluşabilecek deadlock durumları için retry gerekliliği.

## İlgili ADR Kayıtları

- ADR-004 — Batch Processing
- ADR-005 — PostgreSQL COPY / Npgsql
- ADR-011 — Transactional Outbox
- ADR-012 — Checkpoint & Recovery