# **Customer Data Import Platform (CDIP)**
## **Technical Project Blueprint & Requirements Specification**
**Doküman Versiyonu:** 1.0

**Proje Adı:** Customer Data Import Platform (CDIP)

**Proje Türü:** High-Volume Data Processing & Integration System

**Backend:** .NET 10 / C#

**Database:** PostgreSQL

**Architecture:** Clean Architecture + Asynchronous Background Processing

**Doküman Durumu:** Requirements Analysis & Architecture Design

**Geliştirme Durumu:** Not Started

# **1. Problem Tanımı**
Bir kurum, farklı kaynaklardan elde ettiği müşteri verilerini merkezi veritabanına aktarmak istemektedir.

Bu kapsamda kullanıcılar sisteme CSV dosyaları yükleyebilecek ve yüklenen dosyalardaki müşteri kayıtları belirli iş kurallarına göre kontrol edilerek veritabanına aktarılacaktır.

Sistem, tek bir dosyada 1 milyon satıra kadar veri işleyebilecek şekilde tasarlanmalıdır.

Dosya içerisindeki her kayıt belirli validasyon süreçlerinden geçirilmeli, hatalı kayıtlar ayrıştırılmalı ve uygun kayıtlar merkezi müşteri veritabanına aktarılmalıdır.

İşlemler arka planda yürütülmeli ve kullanıcılar yükledikleri dosyaların işlenme durumunu takip edebilmelidir.
# **2. Projenin Amaçları**
- Yüksek hacimli CSV dosyalarını performanslı şekilde işlemek.

- Dosya işleme süreçlerini API isteklerinden bağımsız hale getirmek.

- Bellek tüketimini kontrol altında tutmak.

- Teknik ve iş kurallarına göre veri doğrulamak.

- Hatalı ve mükerrer kayıtları birbirinden ayırmak.

- Geçerli kayıtları merkezi veritabanına aktarmak.

- İşlem durumlarını ve ilerlemeyi takip edebilmek.

- Kesinti durumlarında veri kaybını önlemek.

- Aynı anda birden fazla dosya işleyebilmek.

- Test edilebilir ve sürdürülebilir bir mimari oluşturmak.
# **3. Fonksiyonel Gereksinimler**
## **3.1. Dosya Yönetimi**
Sistem aşağıdaki özellikleri desteklemelidir:

- CSV dosyası yükleme servisi.

- Dosya boyutu kontrolü.

- Dosya formatı ve içerik kontrolü.

- Yüklenen dosyaların kayıt altına alınması.

- Her dosya için benzersiz ImportJob ID oluşturulması.

- Yüklenen dosyaların geçmişe dönük listelenmesi.

- Dosya bazlı işlem detaylarının görüntülenmesi.

Her dosya için aşağıdaki bilgiler tutulmalıdır:

- ImportJob ID

- File Name

- File Size

- File Hash (SHA-256)

- Upload Date

- Processing Start Date

- Processing End Date

- Total Rows

- Processed Rows

- Successful Rows

- Failed Rows

- Duplicate Rows

- Status
## **3.2. Veri İşleme**
CSV dosyasındaki kayıtlar satır bazında işlenmelidir.

Her kayıt için aşağıdaki kontroller yapılacaktır:

**Zorunlu alan kontrolleri**

- Customer ID boş olamaz.

- First Name boş olamaz.

- Last Name boş olamaz.

- National ID boş olamaz.

- Email boş olamaz.

**Format kontrolleri**

- T.C. kimlik numarası 11 haneli olmalıdır.

- T.C. kimlik numarası algoritmik doğrulamadan geçmelidir.

- E-posta adresi geçerli formatta olmalıdır.

- Telefon numarası belirlenen formata uygun olmalıdır.

- Birth Date geçerli bir tarih olmalıdır.

- Created Date geçerli bir tarih olmalıdır.

**İş kuralı kontrolleri**

- Customer ID benzersiz olmalıdır.

- Aynı müşteri tekrar oluşturulmamalıdır.

- Geçersiz kayıtlar merkezi veritabanına aktarılmamalıdır.

T.C. kimlik numarası doğrulamasında yalnızca 11 hane kontrolü yeterli kabul edilmeyecektir. İlk hanenin sıfır olmaması ve ilgili checksum algoritmasının doğrulanması da gerekecektir. Bu kontrol kimlik numarasının gerçekten bir kişiye ait olduğunu kanıtlamaz.

Mükerrer kayıt kontrolü hem dosya içerisinde hem de merkezi veritabanında yapılmalıdır.
## **3.3. CSV Veri Modeli**
CSV dosyalarının aşağıdaki kolonları içerdiği varsayılacaktır:

| **Alan** | **Açıklama** | **Tip** |
| :---: | :---: | :---: |
| Customer ID | Müşteri numarası | String |
| First Name | Ad | String |
| Last Name | Soyad | String |
| National ID | T.C. kimlik numarası | String |
| Email | E-posta adresi | String |
| Phone | Telefon numarası | String |
| Birth Date | Doğum tarihi | Date |
| Created Date | Kayıt tarihi | DateTime |
**Önemli veri modeli kararları:**

- Customer ID ve National ID sayısal işlem yapılmayacak tanımlayıcılar olarak string saklanacaktır.

- Başındaki sıfırlar korunacaktır.

- CSV kolon sırası ve başlıkları kontrol edilecektir.

- Tarih formatları açıkça tanımlanacaktır.

- UTF-8 encoding varsayılan olacaktır.

- Virgül ve noktalı virgül gibi delimiter farklılıkları değerlendirilecektir.

Kesin tarih formatı ve telefon standardı geliştirme öncesinde belirlenecektir.
## **3.4. İşlem Takibi**
Sistem her import işlemini takip edebilmelidir.

Desteklenecek durumlar:

| **Status** | **Açıklama** |
| :---: | :---: |
| Pending | İşlem kuyruğa alınmış, henüz başlamamış |
| Processing | Dosya işleniyor |
| Completed | Bütün kayıtlar başarıyla işlendi |
| Partially Completed | Başarılı ve hatalı kayıtlar mevcut |
| Failed | İşlem teknik veya sistemsel hata nedeniyle tamamlanamadı |
Completed ve Partially Completed durumları ayrıştırılmalıdır.

Örneğin:

- 10.000 kayıt, 10.000 başarılı → Completed

- 10.000 kayıt, 9.500 başarılı, 500 hatalı → Partially Completed

- Dosyanın okunamaması veya işin tamamlanamaması → Failed

Mükerrer kayıtların nasıl sayılacağı ayrıca tanımlanacaktır. Önerilen yaklaşımda mükerrer kayıtlar başarılı yeni insert olarak sayılmayacak ve ayrı sayaçta tutulacaktır.
## **3.5. Hata ve Raporlama Yönetimi**
Her hatalı kayıt için aşağıdaki bilgiler tutulacaktır:

- ImportJob ID

- CSV Row Number

- Customer ID (varsa)

- Error Code

- Error Message

- Invalid Field

- Original Row Data

Hatalı kayıtlar ayrı bir API üzerinden listelenebilmelidir.

Hata raporu CSV formatında dışarı aktarılabilmelidir.

Ayrıca işlem sonunda aşağıdaki bilgileri içeren bir özet oluşturulmalıdır:

- Toplam kayıt sayısı

- Başarılı kayıt sayısı

- Hatalı kayıt sayısı

- Mükerrer kayıt sayısı

- Toplam işlem süresi

- İşlem durumu
# **4. Non-Functional Requirements**


| **Gereksinim** | **Açıklama** |
| :---: | :---: |
| Performance | Tek dosyada 1 milyon satıra kadar destek |
| Scalability | Birden fazla Worker desteği |
| Memory Management | Streaming ve Batch Processing |
| Reliability | Worker kesintilerine karşı dayanıklılık |
| Data Integrity | Transaction ve duplicate kontrolü |
| Maintainability | Clean Architecture |
| Testability | Unit ve Integration Tests |
| Observability | Logging, Metrics, Tracing |
| Security | Hassas müşteri verilerinin korunması |
# **5. Mimari Tasarım**
Proje Clean Architecture yaklaşımıyla geliştirilecektir.

Ana katmanlar:

1. API Layer

2. Application Layer

3. Domain Layer

4. Infrastructure Layer

5. Worker Layer
## **5.1. Sistem Akışı**
CSV Upload → API → File Storage → ImportJob → Message Queue → Background Worker → CSV Streaming → Validation Engine → Batch Processing → PostgreSQL → Import Result

Detaylı akış:

1. Kullanıcı CSV dosyasını yükler.

2. API dosya formatını ve boyutunu kontrol eder.

3. Dosya kalıcı storage alanına kaydedilir.

4. ImportJob oluşturulur.

5. İş kuyruğa gönderilir.

6. Worker mesajı tüketir.

7. CSV streaming yöntemiyle okunur.

8. Kayıtlar batch'lere ayrılır.

9. Validation Engine kayıtları kontrol eder.

10. Hatalı ve mükerrer kayıtlar ayrıştırılır.

11. Geçerli kayıtlar staging tablosuna aktarılır.

12. Staging üzerinden merkezi müşteri tablosuna aktarım gerçekleştirilir.

13. Checkpoint ve sayaçlar güncellenir.

14. ImportJob tamamlanır.

15. Kullanıcı sonucu API üzerinden görüntüler.
## **5.2. Asenkron İşleme**
API ile Worker birbirinden bağımsız çalışacaktır.

Başlangıç mimarisinde RabbitMQ kullanılacaktır.

RabbitMQ'nun tercih edilme nedeni:

- API ve Worker bağımsız ölçeklenebilir.

- Yüksek istek yoğunluğunda işler kuyrukta bekletilebilir.

- Mesaj teslimi ve tekrar deneme mekanizmaları kullanılabilir.

- Birden fazla Consumer çalıştırılabilir.

Transactional Outbox yaklaşımı değerlendirilecek ve veritabanı ile mesaj kuyruğu arasındaki tutarlılık güvence altına alınacaktır.
# **6. Teknoloji Stack**


| **Katman** | **Teknoloji** |
| :---: | :---: |
| Backend | .NET 10 / C# |
| Architecture | Clean Architecture |
| API | ASP.NET Core Web API |
| Background Processing | .NET Worker Service |
| Message Broker | RabbitMQ |
| Database | PostgreSQL |
| ORM | Entity Framework Core |
| Bulk Insert | PostgreSQL COPY / Npgsql |
| CSV Parsing | CsvHelper |
| File Storage | Local Storage (Development), S3 / Azure Blob (Production) |
| Logging | Serilog |
| Monitoring | OpenTelemetry |
| Testing | xUnit |
| Mocking | NSubstitute |
| Load Testing | k6 |
| Benchmarking | BenchmarkDotNet |
| Containerization | Docker |
| Documentation | Swagger / OpenAPI |
Teknoloji seçimleri ADR kayıtlarında gerekçelendirilecektir.
# **7. Data Processing Strategy**
## **7.1. Streaming**
Dosyanın tamamı belleğe yüklenmeyecektir.

CSV satırları sırayla okunacak ve işlenecektir.

CsvHelper ile streaming parsing gerçekleştirilecektir.
## **7.2. Batch Processing**
Kayıtlar belirli büyüklükteki gruplara ayrılacaktır.

Başlangıç batch boyutu: 5.000 kayıt.

Test edilecek batch boyutları:

- 1.000

- 5.000

- 10.000

- 20.000

Nihai değer performans testleri sonucunda belirlenecektir.
## **7.3. Bulk Insert**
PostgreSQL'in COPY mekanizması kullanılacaktır.

Npgsql Binary COPY desteği değerlendirilecektir.

EF Core normal CRUD işlemlerinde kullanılmaya devam edecektir.
## **7.4. Staging Table**
Geçerli kayıtlar öncelikle staging tablosuna aktarılacaktır.

Ardından merkezi Customer tablosuna kontrollü aktarım gerçekleştirilecektir.

Staging katmanı sayesinde duplicate kontrolü, veri karşılaştırması ve merkezi tabloya aktarım daha kontrollü yapılabilecektir.
# **8. Reliability ve Fault Tolerance**
## **8.1. Idempotency**
İki seviyede kontrol yapılacaktır:

**Dosya seviyesi:**

- SHA-256 hash hesaplanması.

- Daha önce yüklenen dosyanın kontrol edilmesi.

- Aynı dosyanın tekrar gönderilmesine ilişkin politika.

**Kayıt seviyesi:**

- Customer ID üzerinden duplicate kontrolü.

- Veritabanı UNIQUE constraint.

- Aynı kaydın eşzamanlı eklenmesine karşı koruma.
## **8.2. Retry**
Geçici bağlantı ve veritabanı hatalarında kontrollü retry uygulanacaktır.

Kalıcı hatalarda sonsuz retry yapılmayacaktır.

Başarısız mesajlar için Dead Letter Queue değerlendirilecektir.
## **8.3. Checkpoint**
Her başarılı batch sonrasında ilerleme bilgisi saklanacaktır.

Worker yeniden başladığında son başarılı batch üzerinden devam edecektir.

Batch verisi ve checkpoint güncellemesi mümkün olduğunca aynı veritabanı transaction'ı içerisinde gerçekleştirilecektir.

RabbitMQ ACK işlemi kalıcı işlem durumu güvence altına alındıktan sonra yapılacaktır.
## **8.4. Transaction Management**
Tüm dosya tek bir transaction içerisinde işlenmeyecektir.

Her batch kendi transaction sınırına sahip olacaktır.

Böylece başarısız bir batch daha önce başarıyla tamamlanan batch'leri etkilemeyecektir.
# **9. Concurrency ve Parallel Processing**
Birden fazla CSV dosyası eşzamanlı işlenebilecektir.

Kontrol edilecek noktalar:

- Worker sayısı.

- Consumer concurrency.

- Database connection pool.

- CPU ve RAM kullanımı.

- Batch boyutu.

- Database locking.

- Duplicate insert girişimleri.

- Queue kapasitesi.

Kontrolsüz paralellikten kaçınılacaktır.
# **10. Önerilen Veritabanı Tabloları**
İlk tasarımda aşağıdaki tablolar oluşturulacaktır:

| **Tablo** | **Görev** |
| :---: | :---: |
| ImportJobs | Dosya ve işlem bilgileri |
| ImportBatches | Batch ve checkpoint bilgileri |
| Customers | Merkezi müşteri kayıtları |
| StagingCustomers | Geçici aktarım kayıtları |
| ImportErrors | Hatalı satırlar |
| OutboxMessages | Güvenilir mesaj gönderimi |
Önemli veritabanı kararları:

- Customer ID için benzersizlik kuralı.

- National ID için benzersizlik kuralının iş gereksinimine göre belirlenmesi.

- ImportJob ilişkilerinin tanımlanması.

- Sorgu performansı için uygun indexler.

- Transaction ve concurrency kontrolleri.
# **11. API Tasarımı**
Önerilen REST endpoint'leri:

| **Method** | **Endpoint** | **Açıklama** |
| :---: | :---: | :---: |
| POST | /api/imports | CSV yükleme ve iş oluşturma |
| GET | /api/imports | Import geçmişini listeleme |
| GET | /api/imports/{id} | İşlem detayını görüntüleme |
| GET | /api/imports/{id}/errors | Hatalı kayıtları listeleme |
| GET | /api/imports/{id}/errors/export | Hata raporunu CSV indirme |
| GET | /api/imports/{id}/summary | İşlem özeti |
API tasarımında pagination, uygun HTTP status code kullanımı ve merkezi hata yönetimi uygulanacaktır.
# **12. Test Strategy**
## **12.1. Unit Tests**
- Customer ID zorunlu alan kontrolü.

- First Name ve Last Name kontrolü.

- T.C. kimlik numarası checksum doğrulaması.

- E-posta format kontrolü.

- Telefon format kontrolü.

- Doğum tarihi kontrolü.

- İş kuralları.

- Duplicate kontrolü.

- Batch oluşturma.

- ImportJob status geçişleri.
## **12.2. Integration Tests**
- CSV upload.

- ImportJob oluşturulması.

- RabbitMQ mesaj tüketimi.

- Worker processing.

- CSV parsing.

- PostgreSQL COPY aktarımı.

- Staging aktarımı.

- Transaction rollback.

- Error kayıtlarının oluşturulması.

- CSV hata raporu dışa aktarımı.
## **12.3. Failure Tests**
- Worker işlem sırasında kapanması.

- Database bağlantısının kesilmesi.

- RabbitMQ bağlantısının kesilmesi.

- Aynı mesajın tekrar teslim edilmesi.

- Bozuk CSV dosyası.

- Eksik kolonlar.

- Geçersiz encoding.

- Batch aktarımı sırasında hata.
## **12.4. Concurrency Tests**
- Aynı dosyanın tekrar gönderilmesi.

- Farklı dosyalarda aynı Customer ID.

- Aynı müşteri için eşzamanlı insert.

- Birden fazla Worker'ın aynı anda çalışması.

- Birden fazla CSV'nin eşzamanlı işlenmesi.
## **12.5. Performance Tests**
Test dosyaları:

- 100.000 kayıt

- 500.000 kayıt

- 1.000.000 kayıt

Takip edilecek metrikler:

- Total Processing Time

- Throughput

- Peak Memory Usage

- CPU Usage

- Batch Duration

- Database Insert Duration

- Queue Length

- Failed Rows

- Duplicate Rows

Performans testleri gerçek sonuçlarla raporlanacaktır.
# **13. Güvenlik**
- Dosya formatı ve içerik doğrulaması.

- Dosya boyutu sınırı.

- Güvenli dosya isimlendirmesi.

- Hassas müşteri bilgilerinin loglara yazılmaması.

- Storage erişim kontrolleri.

- Connection string ve secret yönetimi.

- API yetkilendirmesi.

- CSV export sırasında Formula Injection riskinin önlenmesi.

- Veri saklama ve silme politikası.
# **14. Deliverables – Teslim Edilecekler**
Ödevin teslim gereksinimlerine göre:

1. Çalışır durumda backend projesi.

2. En az 10.000 kayıt içeren örnek CSV dosyası.

3. Veritabanı şeması.

4. Migration dosyaları.

5. API endpoint dokümantasyonu.

6. Unit Tests.

7. Integration Tests.

8. Dockerfile.

9. Docker Compose.

10. Kurulum ve çalıştırma adımlarını içeren README.

11. Mimari tasarım dokümantasyonu.

12. ADR kayıtları.

Bonus:

- React tabanlı basit bir yönetim arayüzü.

- Dosya yükleme ekranı.

- Import geçmişi.

- İşlem durum göstergesi.

- Hata kayıtları tablosu.

- Hata raporu indirme.

Arayüz zorunlu değildir. Öncelik backend kalitesi ve gereksinimlerin eksiksiz karşılanmasıdır.
# **15. Architecture Decision Records (ADR)**


| **ADR** | **Konu** | **Durum** |
| :---: | :---: | :---: |
| ADR-001 | Clean Architecture | Proposed |
| ADR-002 | RabbitMQ | Proposed |
| ADR-003 | Streaming CSV Processing | Proposed |
| ADR-004 | Batch Processing | Proposed |
| ADR-005 | PostgreSQL COPY / Npgsql | Proposed |
| ADR-006 | Idempotency | Proposed |
| ADR-007 | Transaction Management | Proposed |
| ADR-008 | Retry & Fault Tolerance | Proposed |
| ADR-009 | Staging Table | Proposed |
| ADR-010 | Parallel Processing | Proposed |
| ADR-011 | Transactional Outbox | Proposed |
| ADR-012 | Checkpoint & Recovery | Proposed |
| ADR-013 | Identifier Strategy | Proposed |
# **16. Development Roadmap**


| **Phase** | **İçerik** |
| :---: | :---: |
| 1 | Gereksinim analizi ve mimari tasarım |
| 2 | ADR kayıtlarının oluşturulması |
| 3 | Domain ve Database Design |
| 4 | Clean Architecture Solution |
| 5 | CSV Upload API |
| 6 | ImportJob Management |
| 7 | RabbitMQ ve Worker |
| 8 | CSV Streaming ve Validation |
| 9 | Batch Processing ve PostgreSQL COPY |
| 10 | Staging ve merkezi DB aktarımı |
| 11 | Duplicate, Retry ve Recovery |
| 12 | Hata yönetimi ve raporlama API'leri |
| 13 | Unit ve Integration Tests |
| 14 | Load ve Performance Tests |
| 15 | Docker, README ve API Documentation |
| 16 | Bonus UI (opsiyonel) |
# **17. Açık Mimari Sorular ve Varsayımlar**
Kodlamaya başlamadan önce aşağıdaki konular netleştirilecektir:

1. Customer ID sistem genelinde mi yoksa veri kaynağı bazında mı benzersiz?

2. National ID için global benzersizlik zorunlu mu?

3. Aynı müşteri tekrar geldiğinde kayıt reddedilecek mi, güncellenecek mi?

4. Aynı dosyanın tekrar yüklenmesine izin verilecek mi?

5. Hatalı kayıtlar için maksimum raporlama boyutu ne olacak?

6. CSV tarih formatı ne olacak?

7. Telefon numarası hangi standarda göre doğrulanacak?

8. Dosya boyutu için üst sınır ne olacak?

9. Bir dosya içerisinde kısmi başarı kabul edilecek mi?

10. Kullanıcılar devam eden import işlemlerini iptal edebilecek mi?

Bu soruların cevapları iş kurallarına ve mimari kararlara yansıtılacaktır.
# **18. Proje Geliştirme Prensibi**
Bu proje yalnızca teknik gereksinimleri karşılamak amacıyla geliştirilmeyecektir.

Her teknoloji ve mimari kararın arkasındaki neden anlaşılacaktır.

Her geliştirme aşamasında:

1. Problem tanımlanacak.

2. Alternatif çözümler değerlendirilecek.

3. Mimari karar dokümante edilecek.

4. Kod geliştirilecek.

5. Unit ve Integration testleri yazılacak.

6. Hata senaryoları test edilecek.

7. Performans ölçümleri gerçekleştirilecek.

8. Dokümantasyon güncellenecek.

**Temel hedef:** Projeyi geliştiren kişinin kullanılan tüm teknolojilere, mimari kararlara, veri akışına ve test senaryolarına teknik olarak hakim olması.

**Project:** Customer Data Import Platform (CDIP)

**Version:** 1.0

**Status:** Requirements Analysis & Architecture Design

**Next Milestone:** ADR-001 – Clean Architecture Decision


