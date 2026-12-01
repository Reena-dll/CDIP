# ADR-004 — Batch Processing

## Durum

Accepted

## Tarih

2026-12-01

## Bağlam

CDIP sisteminde bir CSV dosyası maksimum 1.000.000 müşteri kaydı içerebilir. Tüm kayıtların tek bir transaction içerisinde işlenmesi yüksek bellek tüketimine, uzun transaction sürelerine ve hata durumunda yüksek yeniden işleme maliyetine neden olabilir.

## Karar

CSV kayıtlarının başlangıçta 5.000 satırlık batch'ler halinde işlenmesine karar verilmiştir.

- Batch'ler bağımsız transaction kapsamında işlenir.
- Başarılı, hatalı ve mükerrer kayıtlar aynı batch içerisinde değerlendirilir.
- Her batch tamamlandığında ImportJob sayaçları güncellenir.
- Tamamlanan batch'ler import_batches tablosunda saklanır.
- Batch numarası ve satır aralığı checkpoint olarak kullanılır.
- Son batch, 5.000 kayıttan daha az kayıt içerebilir.
- Başlangıç batch büyüklüğü performans testleri sonucunda yeniden değerlendirilecektir.

## Alternatifler

- Satır bazlı işlem: Yüksek veritabanı işlem maliyeti nedeniyle tercih edilmemiştir.
- Tek transaction: Yüksek rollback maliyeti ve uzun transaction süresi nedeniyle tercih edilmemiştir.

## Sonuçlar

- Kontrollü bellek tüketimi.
- Daha kısa transaction süreleri.
- Batch bazlı ilerleme takibi.
- Checkpoint ve recovery mekanizmalarına destek.
- Dosyanın tamamı yerine yalnızca başarısız batch'in yeniden işlenebilmesi.

Batch'lerin CSV akışından oluşturulması ve otomatik recovery işlemleri sonraki entegrasyon aşamasında tamamlanacaktır.

## İlgili ADR Kayıtları

- ADR-003 — Streaming CSV Processing
- ADR-005 — PostgreSQL COPY / Npgsql
- ADR-007 — Transaction Management
- ADR-012 — Checkpoint & Recovery