# ADR-001: Clean Architecture

- **Durum:** Önerildi (Proposed)
- **Tarih:** 30.11.2026

## 1. Bağlam (Context)

Customer Data Import Platform (CDIP), farklı kaynaklardan gelen CSV dosyalarını işleyerek müşteri kayıtlarını merkezi PostgreSQL veritabanına aktaran bir backend uygulamasıdır.

Sistem iki temel uygulama giriş noktasına sahip olacaktır:

- **API:** Dosya yükleme, import işlemi oluşturma, işlem durumunu takip etme ve hata raporlarını sunma.
- **Worker:** Arka planda CSV dosyalarını okuma, kayıtları doğrulama, duplicate kontrollerini gerçekleştirme ve uygun kayıtları veritabanına aktarma.

Bu iki uygulamanın ortak iş kurallarını kullanması gerekmektedir.

İş kurallarının veritabanı, mesaj kuyruğu veya dosya depolama gibi altyapı teknolojilerine doğrudan bağımlı olması; test edilebilirliği, bakım kolaylığını ve gelecekte teknoloji değişikliği yapabilme esnekliğini olumsuz etkileyebilir.

Bu nedenle uygulamanın sorumluluklarının birbirinden ayrıldığı ve bağımlılıkların iş kurallarına doğru yönlendirildiği bir mimari yaklaşım gerekmektedir.

## 2. Karar (Decision)

CDIP projesinde Clean Architecture yaklaşımı kullanılacaktır.

Uygulama aşağıdaki temel katmanlardan oluşacaktır:

### 2.1. Domain

Sistemin temel iş modellerini ve iş kurallarını barındıracaktır.

Örnek sorumluluklar:

- Customer
- ImportJob
- ImportBatch
- İş kuralları ve domain davranışları

Domain katmanı herhangi bir dış teknolojiye veya altyapı katmanına bağımlı olmayacaktır.

### 2.2. Application

Uygulamanın kullanım senaryolarını ve iş akışlarını yönetecektir.

Örnek sorumluluklar:

- CSV import işlemini başlatma
- Müşteri kayıtlarını doğrulama
- Import işleminin durumunu takip etme
- Repository ve gerekli servis arayüzlerini tanımlama
- Uygulama seviyesindeki iş akışlarını yönetme

Application katmanı Domain katmanına bağımlı olacaktır. Veritabanı ve mesajlaşma gibi altyapı detayları soyutlamalar üzerinden kullanılacaktır.

### 2.3. Infrastructure

Application katmanında tanımlanan arayüzlerin teknik gerçekleştirimlerini içerecektir.

Örnek sorumluluklar:

- PostgreSQL bağlantısı ve veri erişimi
- Npgsql ve PostgreSQL COPY işlemleri
- RabbitMQ entegrasyonu
- Dosya depolama işlemleri
- Teknik loglama ve dış sistem entegrasyonları

Infrastructure katmanı, Application ve gerektiğinde Domain katmanına bağımlı olacaktır.

### 2.4. Presentation / Entry Points

Sistemin dış dünyaya açılan giriş noktaları ayrı uygulamalar olarak yapılandırılacaktır.

**API:**
- REST endpoint'leri
- HTTP istek ve yanıt yönetimi
- Dosya yükleme
- Import geçmişi ve durum sorgulama

**Worker:**
- Background job işleme
- RabbitMQ mesajlarını tüketme
- Import işlemlerini yürütme

Her iki uygulama da Application katmanındaki kullanım senaryolarını çalıştıracaktır.

## 3. Bağımlılık Kuralları (Dependency Rules)

Aşağıdaki kurallar uygulanacaktır:

- Domain hiçbir dış katmana bağımlı olmayacaktır.
- Application, Domain katmanına bağımlı olacaktır.
- Infrastructure, Application tarafından tanımlanan arayüzleri gerçekleştirecektir.
- API ve Worker, Application katmanını kullanacaktır.
- İş kuralları API, Worker veya Infrastructure içerisinde tekrarlanmayacaktır.
- Domain ve Application katmanlarında PostgreSQL, RabbitMQ veya dosya depolama teknolojilerine doğrudan bağımlılık oluşturulmayacaktır.

## 4. Değerlendirilen Alternatifler (Alternatives Considered)

### Alternatif 1: Tek Katmanlı Mimari

Tüm uygulama sorumluluklarının aynı proje içerisinde tutulması.

**Avantajları:**
- Başlangıçta hızlı geliştirme imkânı sağlar.
- Proje yapısı basittir.

**Dezavantajları:**
- İş kuralları ile altyapı detayları birbirine karışabilir.
- Test edilebilirlik azalabilir.
- Proje büyüdükçe bakım ve geliştirme zorlaşabilir.

### Alternatif 2: Klasik Katmanlı Mimari

Presentation, Business ve Data Access gibi katmanlardan oluşan geleneksel yaklaşım.

**Avantajları:**
- Öğrenilmesi ve uygulanması kolaydır.
- Basit uygulamalar için yeterli olabilir.

**Dezavantajları:**
- Bağımlılıkların yönü doğru tasarlanmadığında iş kuralları veri erişim teknolojilerine bağımlı hâle gelebilir.
- İş mantığının altyapıdan bağımsız tutulması daha fazla disiplin gerektirir.

### Alternatif 3: Microservices

Sistemin bağımsız servisler hâlinde geliştirilmesi.

**Avantajları:**
- Servisler bağımsız ölçeklenebilir.
- Servis bazında bağımsız dağıtım yapılabilir.

**Dezavantajları:**
- Dağıtım, izleme, servisler arası iletişim ve hata yönetimi karmaşıklığı artar.
- Bu projenin mevcut kapsamı için gereksiz operasyonel maliyet oluşturabilir.

## 5. Kararın Sonuçları (Consequences)

**Olumlu sonuçlar:**

- İş kuralları altyapı teknolojilerinden bağımsız tutulacaktır.
- Unit test yazmak kolaylaşacaktır.
- API ve Worker aynı uygulama senaryolarını kullanabilecektir.
- Veritabanı veya mesajlaşma teknolojilerinin değiştirilmesi daha kontrollü yapılabilecektir.
- Kodun sorumlulukları daha net ayrılacaktır.

**Olumsuz sonuçlar:**

- Başlangıçta daha fazla proje ve klasör oluşturulacaktır.
- Katmanlar arası soyutlamalar ek geliştirme maliyeti oluşturabilir.
- Gereğinden fazla arayüz ve soyutlama kullanılması kod karmaşıklığını artırabilir.

Bu nedenle yalnızca gerçek bir sorumluluk ayrımı veya bağımlılık ihtiyacı olduğunda yeni soyutlamalar oluşturulacaktır.

## 6. Öngörülen Proje Yapısı (Proposed Solution Structure)

```text
CDIP.sln
│
├── src/
│   ├── CDIP.Domain/
│   ├── CDIP.Application/
│   ├── CDIP.Infrastructure/
│   ├── CDIP.Api/
│   └── CDIP.Worker/
│
├── tests/
│   ├── CDIP.Domain.Tests/
│   ├── CDIP.Application.Tests/
│   ├── CDIP.Infrastructure.Tests/
│   └── CDIP.Api.IntegrationTests/
│
├── docs/
│   └── adr/
│
└── README.md
```

Bu yapı başlangıç için önerilmiştir. Geliştirme sırasında gerçek ihtiyaçlara göre güncellenebilir.

## 7. Referanslar (References)

- Clean Architecture – Robert C. Martin
- Dependency Inversion Principle
- Separation of Concerns