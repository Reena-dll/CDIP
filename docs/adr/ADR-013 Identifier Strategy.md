# ADR-013: Kimliklendirme Stratejisi (Identifier Strategy)

- **Durum:** Önerildi (Proposed)
- **Tarih:** 30.11.2026

## 1. Bağlam (Context)

Sistemdeki veritabanı tablolarının ve müşteri kayıtlarının tutarlı bir şekilde kimliklendirilmesi gerekmektedir.

Platform, farklı kaynaklardan gelen CSV dosyalarını işleyecektir. Müşteri kayıtlarının farklı import işlemleri ve eş zamanlı çalışan süreçler arasında benzersiz şekilde tanımlanabilmesi gerekmektedir.

Bu nedenle hem veritabanı kayıtları hem de müşteri verileri için bir kimliklendirme stratejisi belirlenmelidir.

## 2. Karar (Decision)

Aşağıdaki yaklaşımın benimsenmesi önerilmektedir:

- Veritabanındaki tüm ana tabloların Primary Key alanlarında UUID kullanılacaktır.
- UUID üretiminde zaman sıralı yapısı nedeniyle UUID v7 tercih edilecektir.
- Müşteri kayıtlarının benzersizliğini belirlemek için NationalID alanı kullanılacaktır.
- NationalID alanı Türkiye Cumhuriyeti Kimlik Numarasını (TCKN) temsil edecektir.
- NationalID alanı PostgreSQL üzerinde VARCHAR(11) tipinde tutulacaktır.
- NationalID alanına UNIQUE constraint uygulanacaktır.
- CustomerID alanı, verinin geldiği kaynak sistemin müşteri numarasını temsil edecektir. Global müşteri kimliği olarak kullanılmayacaktır.

## 3. Değerlendirilen Alternatifler (Alternatives Considered)

### Alternatif 1: BIGINT Auto-Increment

Veritabanı tarafından otomatik artan sayısal ID üretilmesi.

**Avantajları:**
- Daha az depolama alanı kullanır.
- İndeksleme açısından verimli olabilir.
- Okunması ve takip edilmesi kolaydır.

**Dezavantajları:**
- ID üretimi veritabanına bağımlıdır.
- Dağıtık sistemlerde merkezi ID üretimi gerektirir.
- Farklı sistemlerden gelen kayıtların birleştirilmesinde ek koordinasyon gerekebilir.

### Alternatif 2: UUID v4

Rastgele UUID üretilmesi.

**Avantajları:**
- Uygulama tarafında bağımsız olarak üretilebilir.
- Dağıtık sistemlerde kullanılabilir.

**Dezavantajları:**
- Rastgele üretildiği için indeks yerelliği UUID v7'ye göre daha zayıftır.

### Alternatif 3: NationalID Alanını Primary Key Olarak Kullanmak

TCKN değerinin doğrudan Customers tablosunun Primary Key alanı olması.

**Avantajları:**
- Ek bir müşteri kimliği üretmeye gerek kalmaz.
- Müşteri benzersizliği doğrudan sağlanabilir.

**Dezavantajları:**
- Hassas kişisel verinin tüm ilişkilerde ve yabancı anahtarlarda kullanılmasına neden olur.
- İş anahtarı ile teknik kayıt kimliğini birbirine bağlar.
- İleride farklı müşteri türlerinin sisteme eklenmesini zorlaştırabilir.

## 4. Kararın Sonuçları (Consequences)

**Olumlu sonuçlar:**
- UUID değerleri veritabanından bağımsız olarak üretilebilir.
- Dağıtık ve eş zamanlı işlem senaryolarına uygun bir kimliklendirme yaklaşımı sağlanır.
- UUID v7, UUID v4'e kıyasla indeks yerelliği açısından avantaj sağlayabilir.
- Müşteri benzersizliği veritabanı seviyesinde garanti altına alınır.
- Teknik kayıt kimliği ile iş anahtarı birbirinden ayrılmış olur.

**Olumsuz sonuçlar:**
- UUID değerleri BIGINT'e göre daha fazla depolama alanı kullanır.
- UUID indeksleri daha büyük olabilir.
- UUID değerlerinin okunması ve manuel takibi sayısal ID'lere göre daha zordur.
- NationalID hassas kişisel veri olduğundan erişim, saklama ve loglama süreçlerinde ek güvenlik önlemleri gerekir.

## 5. Teknik Uygulama Notları (Technical Notes)

| Alan | Kullanılacak Teknoloji / Tip |
|---|---|
| PostgreSQL Primary Key | UUID |
| .NET karşılığı | Guid |
| UUID sürümü | UUID v7 |
| NationalID | VARCHAR(11) |
| NationalID kısıtı | UNIQUE |
| CustomerID | Kaynak sistem müşteri numarası |

UUID üretimi .NET tarafında `Guid.CreateVersion7()` ile gerçekleştirilebilir.

NationalID değerleri loglarda açık şekilde tutulmayacak ve gerekli API yanıtlarında maskelenecektir.

TCKN doğrulaması sırasında uzunluk, rakam kontrolü ve algoritmik kontrol uygulanacaktır. Bu kontroller numaranın gerçek bir kişiye tahsis edildiğini kanıtlamaz.

## 6. Referanslar (References)

- RFC 9562 – Universally Unique IDentifiers (UUIDs)
- PostgreSQL – UUID Data Type Documentation
- .NET – Guid Documentation