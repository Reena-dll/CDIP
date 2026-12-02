# CDIP — API Reference

**Sürüm:** 1.0 · **Tarih:** 2 Aralık 2026

REST API, import oluşturma, geçmiş, ilerleme ve hata raporlama işlemlerini sunar. Bu dokümandaki örnekler sentetik verilerdir. JSON alanları camelCase, enum değerleri string, teknik kimlikler UUID, tarih-saatler ISO 8601 biçimindedir.

## 1. Base URL ve erişim

| Ortam | Base URL |
|---|---|
| Docker veya manuel API | `http://localhost:5080/api` |
| Docker frontend üzerinden Nginx | `http://localhost:5173/api` |

Her API isteğinde `X-Api-Key` header'ı gönderilir. Docker'da `.env` içindeki `API_KEY`, manuel çalıştırmada `Security:ApiKey` User Secrets değeri kullanılır. Anahtar 64 hex karakter olmalıdır. Gerçek anahtarı URL, kaynak kod, commit veya log içine koymayın. HTTP yalnızca loopback demo ortamı içindir; uzak erişimde HTTPS ve kullanıcı bazlı yetkilendirme gerekir.

```powershell
$base = 'http://localhost:5080/api'
$key = Read-Host 'API Key'
$headers = @{ 'X-Api-Key' = $key }
Invoke-RestMethod -Uri "$base/imports/summary" -Headers $headers
```

Manuel frontend `http://localhost:5173` origin'i için CORS yapılandırılmıştır. Docker frontend aynı origin üzerinden `/api` kullanır.

## 2. Endpoint özeti

| Method | Path | Başarılı yanıt |
|---|---|---|
| POST | `/imports` | 202 yeni iş; 200 aynı dosya |
| GET | `/imports` | 200 sayfalı liste |
| GET | `/imports/{id}` | 200 detay |
| GET | `/imports/{id}/errors` | 200 sayfalı hata listesi |
| GET | `/imports/{id}/errors/export` | 200 CSV |
| GET | `/imports/summary` | 200 genel özet |

`{id}`, `ImportJob.Id` teknik UUID değeridir; ProcessNumber değildir. İşlem numarası kullanıcıya gösterilen ayrı bir tanımlayıcıdır. Müşteri CRUD, import iptali ve manuel replay endpoint'leri yoktur.

## 3. POST /imports — CSV yükleme

**Content-Type:** `multipart/form-data` · Form alanı: `file` (tek CSV dosyası).

Dosya boş olmamalı, `.csv` uzantısına sahip olmalı, en fazla 512 MiB olmalıdır. HTTP multipart sınırı ek form verisine izin verecek şekilde ayrıca ayarlanır. En fazla 1.000.000 mantıksal veri kaydı, UTF-8 ve virgül ayracı desteklenir. Dosya yapısı ve iş kuralları Worker tarafından değerlendirilir; 202 kabulü tüm satırların geçerli olduğu anlamına gelmez.

```powershell
curl.exe -i -H "X-Api-Key: $key" -F "file=@samples/customers-10000.csv" "$base/imports"
```

Komutu repository kökünden çalıştırın. Postman'de Body → form-data → `file` → File seçilebilir. Content-Type boundary değerini HTTP istemcisi üretmelidir.

**202 Accepted — örnek** (Location: `/api/imports/{id}` yolunu içeren detay adresi):

```json
{
  "importJobId": "01a236fd-6769-7884-8bb2-327caeb2d501",
  "processNumber": "IMP-20261202-000001",
  "status": "Pending",
  "createdAt": "2026-12-02T14:39:28Z",
  "isDuplicateUpload": false
}
```

**200 OK — aynı SHA-256 içeriği tekrar gönderildiğinde:**

```json
{
  "importJobId": "01a236fd-6769-7884-8bb2-327caeb2d501",
  "processNumber": "IMP-20261202-000001",
  "status": "PartiallyCompleted",
  "createdAt": "2026-12-02T14:39:28Z",
  "isDuplicateUpload": true
}
```

Aynı byte içeriği yeni bir ImportJob oluşturmaz; mevcut işin o anki durumunu döndürür. Dosya adı hash hesabını değiştirmez. Failed işler için de mevcut job döner. Satır bazlı duplicate kontrolü ise ayrı mekanizmadır.

### CSV şeması

```csv
Customer ID,First Name,Last Name,National ID,Email,Phone,Birth Date,Created Date
SAMPLE-1,Test,Customer,10000000832,sample-1@example.com,05321234567,1995-01-01,2026-01-01
```

| Alan | Kurallar |
|---|---|
| Customer ID | Zorunlu, 50 karakter, global unique |
| First Name / Last Name | Zorunlu, ayrı ayrı 100 karakter |
| National ID | Zorunlu, 11 ASCII rakam, checksum, global unique |
| Email | Zorunlu, 254 karakter, trim ve domain lowercase, global unique |
| Phone | Opsiyonel, Türkiye numarası, +90 formatına normalize edilir |
| Birth Date | Opsiyonel, `yyyy-MM-dd`, gelecekte olamaz |
| Created Date | Zorunlu, `yyyy-MM-dd` veya desteklenen ISO 8601 offset/Z timestamp, gelecekte veya doğumdan önce olamaz |

Sekiz başlık da bulunmalıdır; opsiyonel kolonların değerleri boş bırakılabilir. Başlıklar trim/case-insensitive kontrol edilir ve kolon sırası değişebilir. Bilinmeyen veya yinelenen başlıklar, header-only dosyalar ve yapısal parser hataları job seviyesinde hata oluşturabilir. Mantıksal satır kolon sayısı hataları ayrı Validation kaydı olabilir. Kimlik checksum kontrolü kişinin gerçek kimliğini doğrulamaz; testlerde yalnızca sentetik veri kullanın.

## 4. GET /imports — Geçmiş

| Query parametresi | Varsayılan | Açıklama |
|---|---|---|
| page | 1 | 1–1.000.000 |
| pageSize | 20 | 1–100 |
| status | yok | Pending, Processing, Completed, PartiallyCompleted, Failed |

```powershell
Invoke-RestMethod -Uri "$base/imports?page=1&pageSize=20&status=PartiallyCompleted" -Headers $headers
```

Sonuçlar `CreatedAt DESC, Id DESC` sıralıdır. `items` aşağıdaki detay modelini içerir. Sayfa sınır dışında fakat geçerli parametre aralığında ise boş liste dönebilir.

```json
{
  "items": [],
  "page": 1,
  "pageSize": 20,
  "totalCount": 0,
  "totalPages": 0,
  "hasNextPage": false
}
```

Bu örnek boş veritabanı içindir. `totalCount` filtreye uyan kayıt sayısıdır; aktif işler nedeniyle ayrı istekler arasında değişebilir.

## 5. GET /imports/{id} — Detay ve progress

```powershell
$id = Read-Host 'ImportJob ID'
Invoke-RestMethod -Uri "$base/imports/$id" -Headers $headers
```

**200 OK — örnek:**

```json
{
  "id": "01a236fd-6769-7884-8bb2-327caeb2d501",
  "processNumber": "IMP-20261202-000001",
  "fileName": "customers-10000.csv",
  "fileSize": 1100000,
  "status": "PartiallyCompleted",
  "totalRows": 10000,
  "processedRows": 10000,
  "successfulRows": 8500,
  "failedRows": 1000,
  "duplicateRows": 500,
  "progressPercentage": 100,
  "failureReason": null,
  "createdAt": "2026-12-02T14:39:28Z",
  "updatedAt": "2026-12-02T14:39:29.368Z",
  "startedAt": "2026-12-02T14:39:29Z",
  "completedAt": "2026-12-02T14:39:29.368Z",
  "durationSeconds": 0.368
}
```

| Status | Anlamı |
|---|---|
| Pending | Kabul edildi, henüz başlanmadı |
| Processing | İşleniyor, retry veya recovery sürecinde olabilir |
| Completed | Tüm kayıtlar işlendi, hata ve duplicate yok |
| PartiallyCompleted | Tüm kayıtlar değerlendirildi; hata veya duplicate var |
| Failed | Job seviyesinde giderilemeyen hata; önceki batch'ler korunabilir |

`totalRows` ve `progressPercentage` başlangıçta null olabilir. `startedAt`, `completedAt`, `durationSeconds` henüz ilgili aşama gerçekleşmediyse null olabilir. Aktif işte süre başlangıçtan mevcut zamana, terminal işte başlangıçtan bitişe hesaplanır; kesinti dahil olabilir. `failureReason` job seviyesindeki hata açıklamasıdır. Progress yüzdesi tek başına başarı göstergesi değildir. Frontend aktif durumlarda yaklaşık iki saniyede bir polling yapar. Olmayan geçerli UUID için 404 döner.

## 6. GET /imports/{id}/errors — Hatalar

| Query parametresi | Varsayılan | Açıklama |
|---|---|---|
| page | 1 | 1–1.000.000 |
| pageSize | 20 | 1–100 |
| errorType | yok | Validation veya Duplicate |

```powershell
Invoke-RestMethod -Uri "$base/imports/$id/errors?page=1&pageSize=1&errorType=Validation" -Headers $headers
```

**200 OK — örnek:**

```json
{
  "items": [
    {
      "id": "01a23700-0000-7000-8000-000000000001",
      "rowNumber": 8501,
      "customerId": "DOCKER-8500",
      "errorType": "Validation",
      "originalRowData": "DOCKER-8500,Test,Customer,...,invalid-email,...\r\n",
      "details": [
        {
          "errorCode": "INVALID_EMAIL",
          "errorMessage": "Email address is invalid.",
          "invalidField": "Email"
        }
      ],
      "createdAt": "2026-12-02T14:39:29Z"
    }
  ],
  "page": 1,
  "pageSize": 1,
  "totalCount": 1000,
  "totalPages": 1000,
  "hasNextPage": true
}
```

Örnekte ham satır kısaltılmıştır. `rowNumber`, header hariç 1 tabanlı mantıksal kayıt numarasıdır. Her hatalı veya duplicate satır için tek `ImportError`, birden fazla `details` öğesi olabilir. `customerId` ve `invalidField` null olabilir. Sıralama RowNumber artandır. Job yoksa 404; job mevcut fakat hata yoksa boş 200 liste döner. Hassas ham veriyi içeren yanıtları paylaşmayın.

## 7. GET /imports/{id}/errors/export — CSV indirme

```powershell
curl.exe --fail -H "X-Api-Key: $key" -o errors.csv "$base/imports/$id/errors/export"
```

Yanıt `Content-Type: text/csv; charset=utf-8`, `Content-Disposition: attachment; filename="<processNumber>-errors.csv"`, `Cache-Control: no-store` içerir. UTF-8 BOM ve CSV escaping kullanılır. Bu endpoint filtre almadan ilgili importun tüm mevcut hatalarını verir. Hata yoksa header içeren boş rapor alınabilir. Job yoksa 404. Aktif işin raporu anlık verileri içerebilir; nihai rapor için terminal status beklenmelidir.

| CSV kolonu | İçerik |
|---|---|
| Row Number | Mantıksal satır numarası |
| Customer ID | Varsa müşteri iş anahtarı |
| Error Type | Validation / Duplicate |
| Error Codes | Kodlar, ` \| ` ile birleştirilmiş |
| Error Messages | Açıklamalar, ` \| ` ile birleştirilmiş |
| Invalid Fields | Alanlar, ` \| ` ile birleştirilmiş |
| Original Row Data | Orijinal ham kayıt |
| Details | JSON hata detayları |

Ham kayıt newline içerebilir; CSV parser kullanın. Örneğin 1.500 hata kaydı 3.001 fiziksel satıra yayılabilir. CSV formula injection riskini azaltmak için riskli hücrelere apostrof eklenir; veritabanındaki ham içerik değişmez. Bu tüm spreadsheet uygulamaları için mutlak güvenlik garantisi değildir.

Postman normal Send ile içeriği gösterir; Send and Download dosyayı kaydeder. Frontend API Key header'ı ile fetch yapıp Blob üzerinden dosyayı indirir. Sunucu streaming kullanır; tarayıcı Blob'unu bellekte tutabilir.

## 8. GET /imports/summary — Global özet

```powershell
Invoke-RestMethod -Uri "$base/imports/summary" -Headers $headers
```

**200 OK — temiz Docker ortamında örnek CSV sonrası:**

```json
{
  "totalImports": 1,
  "pendingImports": 0,
  "processingImports": 0,
  "completedImports": 0,
  "partiallyCompletedImports": 1,
  "failedImports": 0,
  "processedRows": 10000,
  "successfulRows": 8500,
  "failedRows": 1000,
  "duplicateRows": 500
}
```

Sayaçlar tüm job'lar üzerinden `long` olarak toplanır; aktif veya Failed job'ların commit edilmiş satırları da dahil olabilir. Bu değerler customers tablosunun anlık sayısı yerine import sonuçlarının özetidir. Belirli bir job'un özeti için detail endpoint'i kullanılır; `/imports/{id}/summary` uygulanmamıştır.

## 9. HTTP hata durumları

| Durum | Açıklama |
|---|---|
| 400 Bad Request | Geçersiz upload, pagination veya enum parametresi |
| 401 Unauthorized | Eksik/geçersiz API Key |
| 404 Not Found | Mevcut olmayan job veya eşleşmeyen route |
| 413 Payload Too Large | HTTP/proxy upload boyutu sınırının aşılması |
| 500 Internal Server Error | Beklenmeyen sunucu hatası |

Framework validasyon hataları ProblemDetails/ValidationProblemDetails, bazı controller hataları düz metin dönebilir. Örnek 401: `{"title":"Unauthorized","status":401}`. Bütün hata body'lerinin aynı şemada olduğu varsayılmamalıdır. 202 sonrası Worker hatası HTTP 500 olarak geriye dönmez; job status ve hata raporundan izlenir. Export response başladıktan sonra bağlantı kesilirse eksik CSV alınabilir, indirme tekrarlanmalıdır.

## 10. Doğrulama senaryoları

- Yeni CSV: 202, Location, Pending/Processing, terminal status.
- Aynı içerik: 200, aynı ImportJobId, `isDuplicateUpload=true`.
- Yanlış key: 401; geçerli key: 200.
- Geçmiş/detay, filtre ve pagination; 10.000 örnekte 8.500 başarılı, 1.000 validation, 500 duplicate.
- Export: 1.500 mantıksal hata kaydı; `Import-Csv` ile sayılabilir.

API sözleşmesi, geliştirme sırasında paylaşılan controller/read model kodu ve frontend `api.ts` ile eşleştirilmiştir. Örnek JSON'lar açıklayıcıdır; gerçek UUID, zaman ve dosya boyutu değişir. Tüm route ve hata sözleşmeleri için son clean clone doğrulaması ayrıca yapılmalıdır.

İlgili dokümanlar: [Kurulum](GETTING_STARTED.md) · [Mimari](ARCHITECTURE.md) · [Performans](PERFORMANCE_REPORT.md).
