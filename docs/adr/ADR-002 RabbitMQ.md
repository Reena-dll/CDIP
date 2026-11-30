# ADR-002: RabbitMQ

- **Status:** Proposed
- **Date:** 30.11.2026
- **Related ADRs:** ADR-001, ADR-006, ADR-008, ADR-011, ADR-012

## 1. Context (Bağlam)

CDIP projesinde kullanıcılar CSV dosyalarını API üzerinden sisteme yükleyecektir. Yüklenen dosyaların işlenmesi arka planda gerçekleştirilecektir.

Bir CSV dosyası 1 milyon satıra kadar kayıt içerebilir. Bu nedenle dosyanın HTTP isteği sırasında tamamen işlenmesi yerine, API ve veri işleme süreçlerinin birbirinden ayrılması gerekmektedir.

Sistemin aşağıdaki ihtiyaçları karşılaması beklenmektedir:

- Dosya yükleme işlemi ile veri işleme sürecinin birbirinden bağımsız olması.
- API'nin dosya yükleme sonrasında kullanıcıya hızlıca yanıt verebilmesi.
- Veri işleme sürecinin API'den bağımsız devam edebilmesi.
- Birden fazla dosyanın işlenebilmesi.
- Worker uygulamasının yeniden başlatılması veya beklenmeyen şekilde kapanması durumunda işlerin kaybolmaması.
- Mesajların tekrar teslim edilmesi ihtimaline karşı güvenli işlem yapılabilmesi.
- İşleme durumunun ve ilerlemenin PostgreSQL üzerinden takip edilebilmesi.

## 2. Decision (Karar)

API ve Worker uygulamaları arasındaki asenkron iletişim için **RabbitMQ** kullanılacaktır.

API, dosya yükleme ve ilk doğrulama işlemlerini tamamladıktan sonra ilgili iş kaydını PostgreSQL üzerinde oluşturacaktır.

İşleme talebi RabbitMQ üzerinden Worker uygulamasına iletilecektir.

Genel işlem akışı:

1. Kullanıcı CSV dosyasını API'ye yükler.
2. API dosya formatı ve boyutu gibi ilk kontrolleri gerçekleştirir.
3. Dosya kalıcı depolama alanına kaydedilir.
4. PostgreSQL üzerinde `ImportJob` kaydı oluşturulur.
5. İşleme talebi RabbitMQ kuyruğuna iletilir.
6. Worker mesajı tüketerek ilgili CSV dosyasını işlemeye başlar.
7. İşlem durumu ve ilerleme bilgileri PostgreSQL üzerinde güncellenir.
8. API, kullanıcıya güncel durumu PostgreSQL üzerinden sunar.

API ve Worker ayrı uygulamalar olarak çalışacaktır. Worker, API uygulamasının yaşam döngüsünden bağımsız olarak çalışmaya devam edebilecektir.

## 3. Message Handling (Mesaj Yönetimi)

RabbitMQ mesajları en az bir kez teslim edilebilir (At-least-once delivery).

Bu nedenle aynı mesajın birden fazla kez tüketilmesi ihtimali dikkate alınacaktır.

Aşağıdaki yaklaşımlar uygulanacaktır:

- Mesajlar kalıcı (persistent) olarak yayınlanacaktır.
- Kuyruklar dayanıklı (durable) olarak tanımlanacaktır.
- Worker tarafında manuel ACK/NACK kullanılacaktır.
- Başarılı şekilde tamamlanan mesajlar ACK ile onaylanacaktır.
- Geçici hatalarda retry mekanizması uygulanacaktır.
- Tekrar işlenemeyen mesajlar için Dead Letter Queue (DLQ) değerlendirilecektir.
- Tekrarlanan mesajların veri tutarlılığını bozmaması için idempotency mekanizması uygulanacaktır.

Mesaj teslimi ile veritabanı işlemleri arasındaki tutarlılık ADR-006, ADR-007 ve ADR-011 kapsamında detaylandırılacaktır.

## 4. Alternatives Considered (Değerlendirilen Alternatifler)

### Hangfire

Hangfire, arka plan işlerini yönetmek için kullanılabilecek bir kütüphanedir. Kalıcı job saklama, retry ve dashboard gibi özellikler sunar.

Ancak bu projede API ve Worker arasındaki mesajlaşma altyapısını ayrıca tanımlamak ve mesaj kuyruğu yaklaşımını uygulamak istediğimiz için RabbitMQ tercih edilmiştir.

### In-process BackgroundService

API uygulaması içerisinde `BackgroundService` veya `Task.Run` kullanılarak arka plan işlemleri gerçekleştirilebilir.

Ancak bu yaklaşım API ve Worker süreçlerinin bağımsız çalışmasını sağlamaz. API uygulamasının kapanması veya yeniden başlatılması durumunda işlerin yönetimi daha karmaşık hale gelir.

### RabbitMQ

RabbitMQ, API ve Worker uygulamalarını birbirinden ayırır. Mesajların kuyrukta tutulmasını, tüketici onay mekanizmasını ve hata yönetimini destekler.

Bu nedenle tercih edilmiştir.

## 5. Consequences (Sonuçlar)

### Positive Consequences

- API ve Worker birbirinden bağımsız çalışabilir.
- Uzun süren CSV işleme işlemleri HTTP isteğinden ayrılır.
- Birden fazla iş kuyruğa alınabilir.
- Mesajların kalıcı tutulması ve yeniden teslim edilmesi desteklenir.
- Worker uygulaması bağımsız olarak ölçeklendirilebilir.
- Mesajlaşma altyapısı gelecekte farklı tüketicilerle genişletilebilir.

### Negative Consequences

- RabbitMQ kurulumu ve yönetimi ek operasyonel maliyet oluşturur.
- Mesaj teslimi ve veritabanı işlemleri arasında tutarlılık yönetilmelidir.
- Tekrarlanan mesajların güvenli şekilde işlenmesi gerekir.
- Retry, ACK/NACK ve DLQ gibi mekanizmaların doğru tasarlanması gerekir.
- Sistemin izlenmesi ve hata ayıklaması daha karmaşık hale gelir.

## 6. Technical Notes (Teknik Notlar)

- Mesaj kuyruğu ile PostgreSQL birbirinden bağımsız sistemlerdir.
- İşlerin güncel ve güvenilir durumu PostgreSQL üzerindeki `ImportJob` kaydıdır.
- RabbitMQ mesajı, işin işlenmesi gerektiğini bildiren bir tetikleyicidir; işin tek doğruluk kaynağı değildir.
- Mesaj içerisinde mümkün olduğunca yalnızca `ImportJobId` gibi gerekli referans bilgileri taşınacaktır.
- CSV dosyasının kendisi RabbitMQ mesajı içerisinde taşınmayacaktır.
- Dosya, Worker tarafından erişilebilir kalıcı bir depolama alanında tutulacaktır.
- Veritabanı kaydı ile mesaj yayınlama arasındaki olası tutarsızlık Transactional Outbox yaklaşımıyla ele alınacaktır.
- Worker'ın beklenmedik şekilde kapanması durumunda işin devam ettirilmesi Checkpoint & Recovery yaklaşımıyla sağlanacaktır.

## 7. References (Referanslar)

- [RabbitMQ Documentation](https://www.rabbitmq.com/docs)
- [RabbitMQ Reliability Guide](https://www.rabbitmq.com/docs/reliability)
- [RabbitMQ Consumer Acknowledgements](https://www.rabbitmq.com/docs/confirms)
- ADR-006: Idempotency
- ADR-008: Retry & Fault Tolerance
- ADR-011: Transactional Outbox
- ADR-012: Checkpoint & Recovery


### Worker Message Handling Strategy

RabbitMQ mesajı, CSV dosyasının tamamının işlenmesini temsil etmeyecektir. Mesaj yalnızca ilgili `ImportJob` işleminin başlatılması veya devam ettirilmesi için bir tetikleyici olarak kullanılacaktır.

Worker mesajı tükettiğinde:

1. İlgili `ImportJob` kaydını PostgreSQL üzerinden kontrol edecektir.
2. İşin başka bir Worker tarafından işlenmediğini doğrulayacaktır.
3. İşin sahipliğini kalıcı olarak kaydedecektir.
4. İşin güvenli şekilde yeniden başlatılmasını sağlayacak recovery mekanizmasının mevcut olduğunu doğrulayacaktır.
5. Bu koşullar sağlandığında RabbitMQ mesajına ACK gönderecektir.
6. CSV dosyasını kontrollü batch'ler halinde işleyecektir.
7. Her başarılı batch sonrasında işlem sonuçlarını, sayaçları ve checkpoint bilgisini tutarlı şekilde kaydedecektir.

Worker beklenmedik şekilde kapanırsa PostgreSQL üzerindeki kalıcı iş durumu ve checkpoint bilgileri kullanılarak işlem başka bir Worker tarafından devam ettirilebilecektir.

Bu yaklaşım sayesinde RabbitMQ mesajının yaşam döngüsü ile uzun süren CSV işleme süreci birbirinden ayrılmış olacaktır.