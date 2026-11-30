# ADR-013: Identifier Strategy

- **Status:** Accepted
- **Date:** 30.11.2026
- **Decision Owners:** CDIP Project
- **Related ADRs:** ADR-001, ADR-006, ADR-007, ADR-009, ADR-010

## 1. Context (Bağlam)

CDIP projesi, farklı CSV dosyalarından gelen yüksek hacimli müşteri kayıtlarını merkezi bir veritabanına aktarmayı hedeflemektedir.

Sistemde teknik entity kimlikleri, kaynak sistemden gelen müşteri numaraları, müşteri benzersizlik alanları ve kullanıcıya gösterilecek işlem numaraları birbirinden ayrılmalıdır.

Kimlik stratejisi aşağıdaki ihtiyaçları karşılamalıdır:

- Entity kimliklerinin benzersiz olması.
- Dağıtık Worker uygulamalarında bağımsız kimlik üretimi.
- Yüksek hacimli veri aktarımına uygun veritabanı indeksleme.
- Mükerrer müşteri kayıtlarının engellenmesi.
- Eşzamanlı veri aktarımında veri bütünlüğünün korunması.
- Kullanıcıların import işlemlerini okunabilir işlem numaralarıyla takip edebilmesi.

## 2. Decision (Karar)

### 2.1. Technical Identifiers

Sistemdeki entity primary key alanları UUID tipinde olacaktır.

- .NET veri tipi: Guid
- PostgreSQL veri tipi: UUID
- UUID versiyonu: Version 7

Yeni entity kimlikleri .NET tarafından Guid.CreateVersion7() kullanılarak üretilecektir.

UUID v7, zaman sıralaması özelliği sayesinde rastgele UUID v4 kullanımına kıyasla indeks yerelliğini iyileştirme potansiyeline sahiptir.

Gerçek performans kazanımları performans testleriyle değerlendirilecektir.

### 2.2. Customer Identity Strategy

Customer entity'sinin teknik kimliği ile müşteri benzersizlik alanları birbirinden ayrılacaktır.

| Alan | Görev | Benzersizlik |
|---|---|---|
| Id | Teknik primary key | Global |
| CustomerId | Kaynak müşteri numarası | Global |
| NationalId | T.C. kimlik numarası | Global |
| Email | Normalize edilmiş e-posta adresi | Global |

CustomerId, NationalId ve Email alanları için birbirinden bağımsız UNIQUE constraint tanımlanacaktır.

CustomerId ve NationalId değerleri sayısal veri tipi yerine string olarak saklanacaktır.

NationalId alanı VARCHAR(11), CustomerId alanı VARCHAR(50), Email alanı VARCHAR(254) olarak tanımlanacaktır.

Email değerinde baştaki ve sondaki boşluklar temizlenecek, yalnızca domain kısmı küçük harfe dönüştürülecektir.

Benzersizlik kontrolü belirlenen normalizasyon ve karşılaştırma kurallarıyla tutarlı olacaktır.

### 2.3. Import Process Number

Her ImportJob kaydı teknik UUID kimliğinin yanında kullanıcıya gösterilecek ayrı bir ProcessNumber değerine sahip olacaktır.

Örnek:

IMP-20261130-000001

İşlem numarası aşağıdaki bileşenlerden oluşacaktır:

- IMP: Import işlemi ön eki.
- YYYYMMDD: İşlemin UTC oluşturulma tarihi.
- Sequence Number: PostgreSQL Sequence tarafından üretilen numara.

Sequence günlük olarak sıfırlanmayacaktır.

Sayısal bölüm minimum altı basamak olarak gösterilecektir. Daha büyük değerlerin kullanımına izin verilecektir.

Sequence değerleri arasında boşluk bulunması kabul edilebilir.

ProcessNumber alanı PostgreSQL UNIQUE constraint ile korunacaktır.

Sequence üretim sorumluluğu Infrastructure katmanında olacaktır. Domain katmanı doğrudan PostgreSQL bağımlılığı içermeyecektir.

### 2.4. Duplicate Customer Policy

CustomerId, NationalId veya normalize edilmiş Email alanlarından herhangi birinin mevcut bir müşteriyle çakışması durumunda gelen kayıt mükerrer olarak değerlendirilecektir.

- Mevcut müşteri kaydı korunacaktır.
- Otomatik güncelleme veya Upsert yapılmayacaktır.
- Gelen kayıt DuplicateRows sayacına dahil edilecektir.
- Mükerrerlik nedeni hata raporunda belirtilecektir.

Benzersizlik kontrolü hem CSV dosyası içerisinde hem de merkezi veritabanında uygulanacaktır.

Eşzamanlı insert işlemlerinde nihai veri bütünlüğü PostgreSQL UNIQUE constraint mekanizmasıyla korunacaktır.

Müşteri güncelleme işlemleri gelecekte ayrı bir use case olarak değerlendirilecektir.

## 3. Alternatives Considered (Değerlendirilen Alternatifler)

### Auto Increment Integer / BigInt

Küçük indeks boyutu ve sıralı kimlik üretimi açısından avantajlıdır. Ancak teknik entity kimlikleri için veritabanından bağımsız kimlik üretimi tercih edilmiştir.

### UUID Version 4

Dağıtık sistemlerde bağımsız kimlik üretimini destekler. Ancak rastgele yapısı nedeniyle UUID v7'ye kıyasla indeks yerelliği açısından dezavantaj oluşturabilir.

### UUID Version 7

Dağıtık kimlik üretimini ve zaman sıralamasını desteklediği için teknik primary key stratejisi olarak tercih edilmiştir.

### UUID'nin Kullanıcı İşlem Numarası Olarak Kullanılması

Ek bir alan gerektirmemesi avantajdır. Ancak okunabilirlik ve kullanıcı destek süreçleri nedeniyle ayrı ProcessNumber alanı tercih edilmiştir.

### NationalId'nin Primary Key Olarak Kullanılması

Müşteri benzersizliğini sağlayabilir. Ancak hassas kişisel verinin teknik entity kimliği olarak kullanılmasına neden olacağı için tercih edilmemiştir.

## 4. Consequences (Sonuçlar)

### Positive Consequences

- Teknik kimlik ile iş kimliği birbirinden ayrılır.
- Entity kimlikleri veritabanından bağımsız olarak üretilebilir.
- UUID v7 ile indeks yerelliği iyileştirilebilir.
- Mükerrer müşteri kayıtları engellenir.
- Kullanıcılar okunabilir işlem numaralarıyla import işlemlerini takip edebilir.
- Eşzamanlı veri aktarımında veri bütünlüğü korunabilir.

### Negative Consequences

- UUID alanları integer primary key alanlarına göre daha fazla depolama alanı kullanır.
- Ek UNIQUE indeksler insert işlemlerinde ilave maliyet oluşturur.
- ProcessNumber üretimi için PostgreSQL Sequence yönetimi gereklidir.
- Sequence değerlerinde boşluklar oluşabilir.
- Mükerrerlik kontrolleri ve normalizasyon kurallarının bütün veri işleme süreçlerinde tutarlı uygulanması gerekir.
- Hassas müşteri bilgilerinin korunması için ek güvenlik kontrolleri gereklidir.

## 5. Technical Notes (Teknik Notlar)

- CustomerId ve NationalId değerleri sayısal işlem amacıyla kullanılmayacaktır.
- NationalId doğrulaması checksum algoritmasını içerecektir.
- NationalId doğrulaması gerçek kişi kimliği doğrulaması anlamına gelmez.
- NationalId ve Email gibi hassas bilgiler kontrolsüz şekilde loglanmayacaktır.
- Entity kimliği ile kullanıcıya gösterilen işlem numarası birbirinden bağımsızdır.
- UUID v7 ve ProcessNumber yetkilendirme mekanizması olarak kullanılmayacaktır.
- Mükerrer kayıt kontrolü için satır başına ayrı veritabanı sorgusu yapılmasından kaçınılacaktır.
- Staging, batch processing ve veritabanı constraint mekanizmaları birlikte değerlendirilecektir.
- Physical database mapping, UNIQUE constraint ve Sequence implementasyonları Infrastructure aşamasında gerçekleştirilecektir.

## 6. References (Referanslar)

- RFC 9562 — Universally Unique IDentifiers (UUIDs)
- Microsoft .NET — Guid.CreateVersion7
- PostgreSQL — UUID Data Type
- PostgreSQL — Sequence Functions
- PostgreSQL — Unique Constraints
- ADR-006: Idempotency
- ADR-009: Staging Table
- ADR-010: Parallel Processing