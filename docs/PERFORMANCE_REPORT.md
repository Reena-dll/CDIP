# CDIP — Performans ve Dayanıklılık Raporu

**Sürüm:** 1.0 · **Test tarihleri:** 1–2 Aralık 2026 · **Veri:** sentetik müşteri kayıtları

## 1. Yönetici özeti

CDIP, tek dosyada 1.000.000 kaydı işleme, iki bağımsız dosyayı eşzamanlı işleme ve Worker'ın zorla kapatılması sonrasında kalıcı checkpoint üzerinden devam etme senaryolarında doğrulanmıştır. Ölçümler tek bir geliştirme bilgisayarında yapılmıştır; üretim ortamı kapasite garantisi veya SLA değildir.

| Senaryo | Sonuç |
|---|---|
| Tek CSV, 1.000.000 kayıt | 13,752959 sn; yaklaşık 72.712 kayıt/sn |
| İki CSV, toplam 1.000.000 kayıt | 10,727 sn toplam işleme penceresi; yaklaşık 93.223 kayıt/sn |
| Worker bellek ölçümü (iki Consumer) | En yüksek gözlemlenen Working Set: 175,44 MiB |
| Worker crash recovery | 55.000 kalıcı kayıttan 1.000.000 başarılı kayda; 200 batch, 0 hata/duplicate |
| 150.000 hata kaydı CSV export | Postman'de 980 ms, 40,62 MB response |
| Docker uçtan uca örnek | 10.000 kayıt, 0,368 sn işleme süresi; beklenen 8.500 / 1.000 / 500 dağılımı |

## 2. Test ortamı ve yöntem

| Bileşen | Değer |
|---|---|
| CPU | AMD Ryzen 7 9800X3D |
| Bellek | Yaklaşık 32 GB; Windows TotalPhysicalMemory ölçümü 31,66 GiB |
| Disk | Lexar SSD NQ790 2 TB, NVMe |
| OS | Windows, PowerShell |
| Container altyapısı | Docker Desktop / WSL2 |
| Runtime | .NET 10; geliştirme SDK 10.0.404 |
| DB ve broker | PostgreSQL 17, RabbitMQ 4.3 management image |
| Batch boyutu | 5.000 kayıt |
| Paralel test | Bir Worker process, iki Consumer, prefetch 1 |

İlk üç işleme senaryosunda API/Worker host üzerinde, PostgreSQL ve RabbitMQ Docker içerisinde çalıştırıldı. Docker uçtan uca testinde tüm uygulamalar container içerisinde, ayrı temiz volume'larla çalıştırıldı. GPU bu iş yükünde kullanılmadı. Disk modeli bilinmekle birlikte WSL volume konumu/IOPS, Docker CPU/RAM kotaları ve diğer süreçlerin yükü ayrıca ölçülmedi.

İşleme süresi = `CompletedAt - StartedAt`. Upload ve başlangıçtaki kuyruk bekleme süresi bu değere dahil değildir. Worker işleme penceresi hash doğrulama, CSV preflight, validasyon, batch aktarımı ve DB durum güncellemelerini kapsar. Recovery'de kesinti ve bekleme de bu aralıkta bulunur. Throughput = işlenen satır sayısı / ölçülen süre; yalnızca başarılı insert sayısı değildir.

## 3. Tek dosya — 1.000.000 kayıt

**İşlem:** `IMP-20261201-000004` · **Dosya:** `customers-1000000.csv` · **Tarih:** 1 Aralık 2026.

| Metrik | Ölçüm |
|---|---:|
| Toplam / işlenen | 1.000.000 / 1.000.000 |
| Başarılı | 850.000 |
| Validation | 100.000 |
| Duplicate | 50.000 |
| Batch | 200 × 5.000 |
| Status | PartiallyCompleted (4) |
| Progress | %100 |
| Başlangıç (UTC+03:00, ekranda yuvarlanmış) | 20:01:28.484 |
| Bitiş (UTC+03:00, ekranda yuvarlanmış) | 20:01:42.237 |
| Süre | 13,752959 sn |
| Throughput | ~72.712 kayıt/sn |

Veri dağılımı %85 geçerli, %10 invalid email, %5 duplicate email. Tüm kayıtlar değerlendirilmiş, başarılı olanlar eklenmiş ve 150.000 hata kaydı raporlanmıştır. Bu koşuda Worker peak RAM veya CPU kullanımı ayrıca ölçülmedi.

Aynı dosya 2 Aralık'ta yeniden yüklenmiş, HTTP 200 ve `isDuplicateUpload=true` ile aynı import dönmüş, ikinci ImportJob oluşturulmamıştır. Bu kontrol dosya seviyesinde SHA-256 idempotency'yi doğrular.

## 4. Paralel dosya işleme

**Tarih:** 2 Aralık 2026 · **İşlemler:** `IMP-20261202-000008`, `IMP-20261202-000009` · **Dosyalar:** `customers-parallel-1.csv`, `customers-parallel-2.csv`.

Worker kapalıyken 500.000'er kayıt içeren iki dosya yüklenmiş ve Pending durumları doğrulanmıştır. Her dosyada ayrı benzersiz müşteri aralıkları kullanılmış, Worker `ConsumerCount=2` ile başlatılmıştır.

| İşlem (başlangıç sırasıyla) | Başlangıç UTC+03:00 | Bitiş UTC+03:00 | DB süre (sn) | Başarılı | Hata / duplicate |
|---|---|---|---:|---:|---:|
| A | 17:13:26.900 | 17:13:37.627 | 10,726 | 500.000 | 0 / 0 |
| B | 17:13:26.953 | 17:13:37.570 | 10,617 | 500.000 | 0 / 0 |

SQL ekranında ProcessNumber kolonları görünmediği için A/B satırları belirli dosya adıyla eşleştirilmemiştir; iki iş birlikte doğrulanmıştır. Timestamp gösterimi milisaniye hassasiyetindedir; DB duration değeri yuvarlamadan dolayı 1 ms farklı olabilir.

- Başlangıç farkı: yaklaşık 53 ms.
- İşlem penceresi: en erken başlangıç ile en geç bitiş arası yaklaşık 10,727 sn.
- İşleme süreleri yaklaşık 10,617 sn örtüşmüştür. Bu durum iki işin eşzamanlı aktif olduğunu gösterir.
- Toplam 1.000.000 başarılı kayıt, yaklaşık 93.223 kayıt/sn aggregate throughput, her iki job Completed (3).
- Beklenen batch sayısı: dosya başına 100, toplam 200; bu testte ayrı batch aggregate sorgusu çıktısı alınmamıştır.

Tek dosya koşusu ile karşılaştırıldığında gözlenen toplam süre yaklaşık %22 daha kısa, throughput yaklaşık %28 daha yüksektir. Ancak veri dağılımı, DB'nin başlangıç durumu ve iş yükü farklıdır; bu ölçümler kontrollü 1-vs-2 Consumer benchmark'ı değildir. Farkın tamamı paralel işleme kazancı olarak sunulamaz.

### 4.1. Worker kaynak tüketimi

PowerShell ile `Get-Process CDIP.Worker` üzerinde nominal 250 ms aralıkla örnek alınmıştır:

| Metrik | Ölçüm |
|---|---:|
| İlk gözlemlenen Working Set | 22,54 MiB |
| İşlem öncesi gözlemler | ~93 MiB |
| Maksimum gözlemlenen Working Set | 175,44 MiB |
| İşlem sonrası Working Set | ~166 MiB |
| Son kümülatif CPU Time | 10,828125 CPU-sn |

PowerShell `1MB` sabiti 1.048.576 byte olduğundan raporda MiB kullanılır. Script'teki Peak RAM alanı integer yuvarlaması gösterebildiğinden maksimum gerçek örneklenen RAM sütunu (175,44) esas alınmıştır. Working Set, process'in fiziksel bellekte yerleşik sayfalarını gösterir; managed heap veya private bytes ile aynı değildir. Örneklenmiş maksimum, kesin process lifetime peak değildir. CPU Time, bütün thread'lerin kümülatif işlemci süresidir, anlık CPU yüzdesi değildir; startup ve ölçüm sonrasındaki kısa idle süreyi de içerebilir. PostgreSQL, RabbitMQ, API, Nginx ve işletim sistemi tüketimi bu ölçüme dahil değildir.

Streaming ve 5.000'lik batch tasarımıyla iki eşzamanlı importun düşük gözlemlenen Worker belleğiyle tamamlandığı görülmüştür; farklı satır uzunluğu ve hata oranlarında tüketim değişebilir.

## 5. Worker crash & checkpoint recovery

**İşlem:** `IMP-20261202-000007` · **Dosya:** `customers-recovery-v2-1000000.csv` · **ImportJob ID:** `01a236fd-6769-7884-8bb2-327caeb2d501`.

1. Header dahil 1.000.001 fiziksel satır içeren sentetik CSV hazırlandı; Worker kapalıyken yüklendi.
2. API progress değerini yaklaşık 100 ms aralıkla izleyen PowerShell script'i 50.000 işlenen satır gördüğünde Worker process'ini `Stop-Process -Force` ile durdurdu.
3. DB kontrolünde 11 batch ve 55.000 başarılı kayıt kalıcılaşmıştı. Polling ile gerçek process duruşu arasında 11. batch commit edilmişti. 10. ve 11. batch completed timestamps farkı 87 ms idi.
4. Worker yeniden başlatıldı; ACK edilmemiş mesajın redelivery ve kalıcı lease/checkpoint mekanizması ile işlem devam etti. İlk 11 batch tekrar eklenmedi.
5. Frontend Completed, 1.000.000 başarılı, 0 hata/duplicate gösterdi. SQL batch aggregate ile 200 batch, min=1/max=200 ve aynı sayaçlar doğrulandı.

| Metrik | Sonuç |
|---|---:|
| Script'in son gözlemi | 50.000 |
| Gerçek kalıcı checkpoint | 55.000, batch 11 |
| Kesinti sonrası kalan | 945.000, 189 batch |
| Lease son geçerlilik zamanı (UTC+03:00) | 16:46:57.505 |
| Final batch count | 200 |
| Final işlenen / başarılı | 1.000.000 / 1.000.000 |
| Final hata / duplicate | 0 / 0 |
| Final status / progress | Completed / %100 |
| Toplam başlangıç-bitiş süresi | 192,775 sn (kesinti dahil) |

Bu senaryo Worker process crash dayanıklılığını doğrular; broker, DB veya storage tamamen kaybedildiğinde recovery garantisi değildir. Kesinti sonrası saf işleme süresi ayrı ölçülmedi; 192,775 saniye normal throughput hesabı için kullanılmamalıdır.

Önceki bir recovery hazırlığında kaynak dosya yalnızca 645.416 veri kaydı içermekteydi. Sistem bunların 645.415'ini başarıyla, son eksik kolonlu kaydı Validation olarak işlemişti. Kaynak satır sayısı doğrulandığı için bu sonuç 1 milyon satırlık recovery benchmark'ı olarak kullanılmamıştır.

### 5.1. SQL doğrulama sorgusu

```sql
SELECT COUNT(*) AS batch_count,
       MIN(batch_number) AS first_batch,
       MAX(batch_number) AS last_batch,
       SUM(total_rows) AS total_rows,
       SUM(successful_rows) AS successful_rows,
       SUM(failed_rows) AS failed_rows,
       SUM(duplicate_rows) AS duplicate_rows
FROM import_batches
WHERE import_job_id = '01a236fd-6769-7884-8bb2-327caeb2d501';
```

Yeni koşuda yeni UUID kullanılmalıdır. Batch numarası için UNIQUE constraint ve aggregate sorgusu birlikte checkpoint tutarlılığına kanıt sağlar; bu, tüm müşteri alanlarının bağımsız içerik karşılaştırması değildir.

## 6. Error CSV export

Tek dosyalık 1 milyon satır testinin 150.000 hatalı/mükerrer kaydı `/api/imports/{id}/errors/export` ile Postman üzerinden alınmıştır.

| Metrik | Sonuç |
|---|---:|
| Postman HTTP status | 200 OK |
| Postman response time | 980 ms |
| Postman response size | 40,62 MB (istemci gösterimi) |
| Beklenen mantıksal hata kayıtları | 150.000 |

Bu süre Postman'ın gösterdiği response ölçümüdür; server-only SQL/export süresi veya disk kaydetme süresi değildir. 150.000 kaydın indirilen dosyada bağımsız parser sayımı bu ölçüm için raporlanmamıştır. 10.000 satırlık Docker örneğinin hata CSV'sinde ise 1.500 mantıksal kayıt (1.000 Validation, 500 Duplicate) doğrulanmıştır. 3.001 fiziksel satır görülmesi, tırnak içindeki Original Row Data newline karakterlerinden kaynaklanmıştır. Bu durum CSV formatıyla uyumludur.

## 7. Docker uçtan uca doğrulama

**İşlem:** `IMP-20261202-000001` (ayrı `cdip-full` veritabanı) · 2 Aralık 2026.

| Metrik | Sonuç |
|---|---:|
| Toplam / işlenen | 10.000 / 10.000 |
| Başarılı | 8.500 |
| Validation | 1.000 |
| Duplicate | 500 |
| İşleme süresi | 0,368 sn |
| Throughput | ~27.174 kayıt/sn |
| Status | PartiallyCompleted |

Yedi Compose servisi beklenen duruma geldi; PostgreSQL ve RabbitMQ healthy, migrator ve rabbitmq-init exit 0, API/Worker/frontend Up. Kullanıcı API Key ile giriş, upload, background processing, error export, aynı dosya idempotency ve `docker compose down` / `up -d` sonrasında veri kalıcılığını doğruladı. Volume'lar silinmedi. Bu ayrı ortamda örnek CSV ile tekrarlanabilir bir smoke testtir; 1 milyon satırlık Docker benchmark'ı olarak değerlendirilmemelidir.

## 8. Test kapsamı ve sınırlamalar

Geliştirme boyunca Domain, Application ve Infrastructure testleri (xUnit, NSubstitute, Testcontainers), CSV/DB/RabbitMQ entegrasyonları ve manuel API/Frontend senaryoları yürütüldü. Son geliştirme aşamasındaki beklenen test sayısı 239 olup kullanıcı testlerin başarılı olduğunu bildirmiştir; kesin güncel adet teslim öncesi `dotnet test CDIP.sln` çıktısından tekrar kaydedilmelidir. HTTP controller seviyesinde otomatik testlerin tamamlandığı ayrıca doğrulanmamıştır.

Aşağıdaki çalışmalar için ölçüm veya kapsamlı doğrulama iddiasında bulunulmaz:

- Aynı veri setiyle tekrarlı 1/2/4/8 Consumer karşılaştırması, p50/p95/p99, istatistiksel güven aralıkları.
- Batch size sweep (1.000 / 5.000 / 10.000 / 20.000), tüm sistem CPU/RAM ve disk I/O ölçümleri.
- DB/broker process crash, network partition, volume kaybı, çok host'lu ölçekleme, uzun süreli soak test.
- Full HTTP upload + queue + processing end-to-end latency ve üretim SLA'sı.

Bu sınırlamalar temel gereksinimlerdeki işlevselliğin test edildiği gerçeğini değiştirmez; daha geniş kapasite ve üretim güvenilirliği ayrı testler gerektirir.

## 9. Tekrar üretme rehberi

1. [GETTING_STARTED.md](GETTING_STARTED.md) ile ortamı kurun. Demo smoke test için `samples/customers-10000.csv` kullanın; büyük testlerde farklı, sentetik, benzersiz müşteri aralıkları üretin.
2. Yeni veri seti için CSV header, kayıt sayısı ve dosya yazımının tamamlandığını doğrulayın. Aynı byte içeriği idempotency nedeniyle yeniden işlenmez; değişen dosya hash'i tek başına müşteri duplicate'lerini engellemez. Temiz/ayrı test DB kullanın.
3. `dotnet test CDIP.sln` komutunu çalıştırın. API ve Worker loglarında hassas kayıtları paylaşmayın.
4. Worker process Working Set ve CPU Time örnekleri alın; Docker servisleri ayrıca `docker stats` ile takip edilebilir. Başlangıç ve bitiş timestamp'lerini saklayın.
5. SQL ile status, satır sayaçları, batch count ve duration ölçün. Eşzamanlı koşulda en erken başlangıç–en geç bitiş aralığını esas alın.
6. Recovery için yalnızca izole test ortamında, hedef import Processing ve 0'dan büyük checkpoint durumundayken Worker'ı zorla kapatın; kalıcı checkpoint'i sorgulayıp yeniden başlatın ve final sayaçları doğrulayın.

```sql
SELECT process_number, file_name, status, total_rows, processed_rows,
       successful_rows, failed_rows, duplicate_rows,
       started_at, completed_at,
       ROUND(EXTRACT(EPOCH FROM (completed_at - started_at)), 3) AS duration_seconds
FROM import_jobs
ORDER BY created_at DESC;
```

```powershell
Get-Process CDIP.Worker -ErrorAction SilentlyContinue |
    Select-Object Id, CPU, @{Name='WorkingSet_MiB'; Expression={ [math]::Round($_.WorkingSet64 / 1MB, 2) }}
```

## 10. Sonuç

Ölçülen testlerde CDIP yüksek hacimli CSV importu, dosya seviyesinde kontrollü paralellik, satır bazlı validation/duplicate raporlama, file idempotency ve Worker crash sonrası checkpoint recovery gereksinimlerini karşıladı. Tasarım kararları [ARCHITECTURE.md](ARCHITECTURE.md) ve [ADR kayıtları](adr/) ile açıklanmıştır. Son teslimden önce clean clone kurulumu ve otomatik test sayısı tekrar doğrulanmalıdır.
