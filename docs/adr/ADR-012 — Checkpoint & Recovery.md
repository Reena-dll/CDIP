# ADR-012 — Checkpoint & Recovery

## Durum

Accepted

## Tarih

2026-12-01

## Bağlam

Yüksek hacimli CSV aktarımı sırasında Worker uygulaması beklenmedik şekilde durabilir. Daha önce tamamlanan kayıtların yeniden eklenmesini ve import sayaçlarının bozulmasını engellemek gerekmektedir.

## Karar

Batch bazlı checkpoint ve lease tabanlı recovery mekanizması kullanılacaktır.

- Tamamlanan batch'ler import_batches tablosunda saklanır.
- Batch checkpoint ve müşteri kayıtları aynı transaction içerisinde oluşturulur.
- ImportJob üzerindeki ProcessedRows değeri yeniden işleme başlangıcını belirler.
- Her Worker için benzersiz lease token oluşturulur.
- Lease süresi başlangıçta 120 saniyedir.
- İşleme sırasında lease periyodik olarak ve batch commit işlemlerinde yenilenir.
- Lease zamanları PostgreSQL sistem saati üzerinden hesaplanır.
- Batch yazımı sırasında güncel lease token doğrulanır.
- Süresi dolmuş lease başka bir Worker tarafından devralınabilir.
- Yeniden işleme sırasında dosyanın SHA-256 değeri doğrulanır.
- Daha önce tamamlanmış satırlar tekrar işlenmez.
- RabbitMQ mesajı import kalıcı olarak sonuçlandırıldıktan sonra ACK edilir.
- Terminal durumdaki ImportJob tekrar işlenmez.

## Alternatifler

- Dosyayı baştan işlemek: Gereksiz veritabanı işlemleri nedeniyle tercih edilmemiştir.
- Bellek üzerinde checkpoint: Worker kesintisinde bilgilerin kaybolması nedeniyle tercih edilmemiştir.
- Kalıcı batch checkpoint ve lease: Veri tutarlılığı ve recovery desteği nedeniyle tercih edilmiştir.

## Sonuçlar

- Worker kesintilerinden sonra devam edebilme.
- Tamamlanan batch'lerin tekrar yazılmasının engellenmesi.
- Aynı ImportJob üzerinde eşzamanlı işleme kontrolü.
- Recovery sırasında önceki CSV satırlarının yeniden okunma maliyeti.
- Recovery mekanizmasının RabbitMQ redelivery ve kalıcı dosya depolamasına bağımlı olması.

Bağımsız recovery tarayıcısı ve gerçek süreç kesintisi testleri ayrıca değerlendirilecektir.

## İlgili ADR Kayıtları

- ADR-004 — Batch Processing
- ADR-006 — Idempotency
- ADR-007 — Transaction Management
- ADR-008 — Retry & Fault Tolerance
- ADR-010 — Parallel Processing