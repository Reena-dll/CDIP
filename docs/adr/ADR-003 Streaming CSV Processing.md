# ADR-003 — Streaming CSV Processing

## Durum

Accepted

## Tarih

2026-12-01

## Bağlam (Context)

CDIP sistemi, tek bir CSV dosyasında maksimum 1.000.000 müşteri kaydının işlenmesini desteklemelidir.

Dosyadaki tüm kayıtların aynı anda belleğe alınması yüksek bellek tüketimine, Garbage Collector baskısına ve eşzamanlı import işlemlerinde performans problemlerine neden olabilir.

Bu nedenle düşük bellek tüketimi sağlayan, ölçeklenebilir ve kontrollü bir CSV işleme mekanizmasına ihtiyaç duyulmaktadır.

## Karar (Decision)

CSV dosyalarının Streaming Processing yaklaşımı ile işlenmesine karar verilmiştir.

CSV parsing işlemlerinde CsvHelper kütüphanesi kullanılacaktır.

### Uygulama detayları

- CSV dosyaları Stream üzerinden okunur.
- IAsyncEnumerable kullanılarak kayıtlar sıralı şekilde tüketilir.
- Dosyanın tamamı belleğe alınmaz.
- CsvHelper bağımlılığı Infrastructure katmanında tutulur.
- Application katmanı ICsvCustomerReader abstraction üzerinden CSV verilerine erişir.
- Kolon başlıkları veri kayıtları işlenmeden önce doğrulanır.
- Kolon indeksleri başlangıçta belirlenir.
- Satır validasyonları Application katmanında gerçekleştirilir.
- Domain Value Object kuralları yeniden kullanılır.
- Bir satırdaki birden fazla validasyon hatası birlikte raporlanır.
- Dosya seviyesindeki yapısal hatalar ile satır seviyesindeki validasyon hataları ayrı değerlendirilir.

### CSV formatı

- Encoding: UTF-8, BOM destekli.
- Delimiter: Virgül.
- Maksimum kayıt sayısı: 1.000.000.
- Maksimum alan uzunluğu: 65.536 karakter.
- Kolon sırası bağımsızdır.
- Kolon isimleri büyük/küçük harfe duyarsızdır.
- Eksik, fazla veya tekrarlanan kolon başlıkları dosya hatasıdır.
- Phone ve Birth Date değerleri opsiyoneldir.
- Tüm sekiz kolon başlığı zorunludur.
- Boş fiziksel satırlar atlanır.
- Yalnızca kolon başlığı içeren dosyalar kabul edilmez.
- Birth Date için yyyy-MM-dd formatı kullanılır.
- Created Date için desteklenen ISO 8601 tarih ve zaman formatları kullanılır.

### Sonraki entegrasyon kararları

- Veri aktarımından önce streaming ön kontrol ve toplam kayıt sayımı yapılacaktır.
- Geçerli kayıtlar batch'ler halinde işlenecektir.
- Hatalı kayıtlar ImportError entity'sine dönüştürülerek saklanacaktır.
- Duplicate kontrolleri ve bulk insert işlemleri PostgreSQL üzerinde gerçekleştirilecektir.

## Değerlendirilen Alternatifler

### 1. Dosyanın tamamının belleğe alınması

Uygulama kolaylığı sağlamasına rağmen büyük CSV dosyalarında yüksek bellek tüketimi nedeniyle tercih edilmemiştir.

### 2. String.Split ile manuel CSV parsing

Quoted alanlar, kaçış karakterleri ve çok satırlı CSV kayıtları nedeniyle güvenilir ve sürdürülebilir bir çözüm olarak değerlendirilmemiştir.

### 3. CsvHelper ile Streaming Processing

Standart CSV formatının desteklenmesi, kontrollü bellek tüketimi ve asenkron kayıt tüketimi nedeniyle tercih edilmiştir.

## Sonuçlar (Consequences)

### Avantajlar

- Düşük ve kontrollü bellek tüketimi.
- Büyük CSV dosyalarının işlenebilmesi.
- Batch Processing ile uyumluluk.
- Domain validasyon kurallarının yeniden kullanılabilmesi.
- Satır seviyesinde ayrıntılı hata raporlaması.
- Katmanlar arasında düşük bağımlılık.

### Dezavantajlar

- Harici CSV parsing kütüphanesi bağımlılığı.
- Streaming ön kontrol ve veri aktarımı için dosyanın birden fazla kez okunması gerekebilir.
- Recovery ve checkpoint mekanizmalarının ayrıca geliştirilmesi gerekir.
- Gerçek performansın büyük hacimli dosyalarla ölçülmesi gerekir.

## İlgili ADR Kayıtları

- ADR-001 — Clean Architecture
- ADR-004 — Batch Processing
- ADR-005 — PostgreSQL COPY / Npgsql
- ADR-007 — Transaction Management
- ADR-009 — Staging Table
- ADR-012 — Checkpoint & Recovery
