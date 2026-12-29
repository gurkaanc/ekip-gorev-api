# Kararlar

## Plan ve yapı

Sıra: önce iş kuralları, sonra veri katmanı ve adresler, sonra rapor ve testler.

```
src/EkipGorev.Api
  Domain/          görev modeli ve iş kuralları
  Services/        yükle, kuralı çalıştır, kaydet; rapor sorgusu
  Controllers/     HTTP adresleri
  Data/            EF Core modeli ve örnek veri
  Contracts/       istek ve cevap tipleri
  Infrastructure/  kullanıcı belirleme, hata cevabı
```

Veri modeli: `Users`, `Tasks`, `SubTask` (göreve bağlı), `StatusChanges` (göreve ve kullanıcıya bağlı). `Tasks` tablosunda ayrıca `StartedAt` ve `CompletedAt` tutulur.

Kütüphaneler: EF Core (SQLite), Swashbuckle (Swagger), xUnit.

## Temel kararlar

### 1. İş kuralları `TaskItem` sınıfının içinde
- **Karar:** Geçiş sırası, yetki, alt görev şartı ve 3 görev sınırı `Domain/TaskItem.cs` içinde. Servis yalnızca veriyi yükler ve In Progress sayısını verir.
- **Neden:** Sınır hem durum değişikliğinde hem atama değişikliğinde geçerli. Kural tek yerde durunca ikisi aynı kontrolü kullanıyor ve veritabanı olmadan test edilebiliyor.
- **Alternatif:** Kuralları servise veya controller'a yazmak; ayrı bir doğrulayıcı sınıf.
- **Bedeli:** Sınıf, alt görevlerin yüklenmiş olmasını ve doğru sayının verilmesini çağırandan bekliyor. Unutulursa kural sessizce atlanır.

### 2. SQLite ve her yazma işlemi bir transaction
- **Karar:** Veritabanı SQLite. Değiştiren her işlem "oku, kontrol et, kaydet" adımlarını tek transaction'da yapar.
- **Neden:** Projeyi temiz bilgisayarda sunucu kurmadan çalıştırmak mümkün. Küçük bir ekip için yazmaların sıraya girmesi sorun değil ve 3 görev sınırındaki yarışı da çözüyor.
- **Alternatif:** PostgreSQL ve satır kilidi.
- **Bedeli:** Aynı anda tek yazma işlemi çalışır. Yük artarsa istekler bekler. Başka veritabanına geçilirse eşzamanlılık koruması yeniden düşünülmeli.

### 3. Kullanıcı `X-User-Id` başlığıyla belirtiliyor
- **Karar:** Her istekte kullanıcı Id'si başlıkta gönderilir; rol veritabanından okunur.
- **Neden:** Kayıt, giriş ve JWT istenmiyor. Farklı kullanıcıyı denemek tek satır. Rol istemciden alınmıyor.
- **Alternatif:** Sorgu parametresi, JWT, API anahtarı.
- **Bedeli:** Güvenli değil: herkes başka bir Id yazabilir. Gerçek ortamda kimlik doğrulama şart.

### 4. Rapor tek SQL sorgusu
- **Karar:** Rapor, EF `SqlQuery` ile elle yazılmış tek bir `LEFT JOIN ... GROUP BY` sorgusu.
- **Neden:** Görevler belleğe çekilmiyor, görevsiz kullanıcılar kendiliğinden geliyor. Süre farkı hesabı (`julianday`) LINQ ile açık yazılamıyor.
- **Alternatif:** LINQ ile gruplamak veya görevleri çekip C# tarafında hesaplamak.
- **Bedeli:** Sorgu SQLite'a özgü. Tablo veya sütun adı değişirse derleyici uyarmaz; bunu test yakalar.

### 5. Bilerek yapılmayanlar: repository katmanı, migration, JWT
- **Karar:** Servisler doğrudan `DbContext` kullanıyor; şema `EnsureCreated` ile oluşturuluyor.
- **Neden:** Tek veritabanı ve birkaç sorgu var. `DbContext` zaten bu işi görüyor, ek katman yalnızca aktarma kodu olurdu. Korunacak eski veri olmadığından migration gereksiz.
- **Alternatif:** Repository arayüzleri, EF Migrations.
- **Bedeli:** Servisler EF'e bağlı. Model değişirse veritabanı dosyası silinip yeniden oluşturulmalı.

## Belgede belirtilmeyen durumlar

- **Done göreve alt görev eklenemez** (409). Yoksa Done bir görevin açık alt görevi olurdu.
- **Güncellemeyi ve silmeyi herkes yapabilir**, belgedeki gibi. Bunun sonucu: bir üye başkasının görevini kendine atayıp sonra durumunu değiştirebilir. Atamayı kısıtlamak istenmediği için eklenmedi.
- **Silme kalıcıdır**; alt görevler ve durum geçmişi de silinir.
- **Durum `PUT /api/tasks/{id}` ile değiştirilemez.** Gönderilirse 400 döner, sessizce yok sayılmaz.
- **Tarihler UTC.** "Gecikmiş": son tarih bugünden (UTC) önce ve durum Done değil. Türkiye saatiyle 00.00–03.00 arasında gün bir geriden hesaplanır.
- **Geçmiş son tarihli görev oluşturulabilir.**
- **Ortalama süre saat cinsindendir**, görevin şu anki atanan kişisine yazılır. Son 30 günde tamamlanan görev yoksa `null`.
- **Tamamlanan alt görev geri açılamaz.**

## İş yükü raporu: sorgu, indeks, süre

```sql
SELECT u.Id AS UserId, u.Username,
       SUM(CASE WHEN t.Status IN (0, 1) THEN 1 ELSE 0 END)                 AS OpenTaskCount,
       SUM(CASE WHEN t.Status <> 2 AND t.DueDate < @today THEN 1 ELSE 0 END) AS OverdueTaskCount,
       AVG(CASE WHEN t.Status = 2 AND t.CompletedAt >= @since
                THEN (julianday(t.CompletedAt) - julianday(t.StartedAt)) * 24 END) AS AverageCompletionHours
FROM Users AS u
LEFT JOIN Tasks AS t ON t.AssigneeId = u.Id
GROUP BY u.Id, u.Username
ORDER BY u.Id;
```

İndeks: `Tasks (AssigneeId, Status, DueDate, StartedAt, CompletedAt)`. Sorgunun ihtiyaç duyduğu bütün görev sütunları indekste olduğu için tabloya gidilmiyor (`USING COVERING INDEX`).

10.000 görevle ölçüm (SQL doğrudan SQLite 3.55 üzerinde, uygulama dışında, 2 çekirdekli Linux, ortanca):

| | Süre |
|---|---|
| İndekssiz | 10,4 ms |
| İndeksli | 1,7 ms |

Uygulama üzerinden ölçmek için: `dotnet run --project src/EkipGorev.Api -- seed 10000`.

## Düşünme sorusu: aynı anda iki başlatma

**1. Benim kodumda ne olur?** Biri başarılı olur, diğeri `409 in_progress_limit` alır. Durum değişikliği transaction içinde yapılıyor ve `Microsoft.Data.Sqlite` transaction'ı varsayılan olarak `BEGIN IMMEDIATE` ile başlatıyor; yazma kilidi **sayımdan önce** alınıyor. İkinci istek birincinin commit etmesini bekler, sonra saydığında 3 görev görür. `ApiTests.Concurrent_starts_cannot_exceed_limit` bu senaryoyu dener.

Transaction olmasaydı iki istek de "2 görev var" okuyup ikisi de kaydederdi.

**2. Sınırın aşılmasını nasıl önlerim?** Sayma ve yazmayı bölünemez yaparak. SQLite'ta mevcut çözüm yeterli. PostgreSQL gibi aynı anda birden çok yazara izin veren bir veritabanında tek başına transaction yetmez: transaction başında atanan kullanıcının satırını `SELECT ... FOR UPDATE` ile kilitlerdim (aynı kişiye ait istekler sıraya girer) ya da `SERIALIZABLE` seviyesini kullanıp çakışan isteği yeniden denerdim.

## Ek özellikler

- **Eşzamanlılık koruması ve testi:** Düşünme sorusundaki açık gerçek bir hata olurdu; çözümü birkaç satırdı.
- **Swagger ve `.http` dosyası:** API'yi arayüz olmadan denemeyi kolaylaştırıyor.
- **`GET /api/users`:** Hangi Id'nin kim olduğunu API'den görmek için.
- **Tek tip hata kodu (`code`):** İstemci, Türkçe mesajı ayrıştırmadan hatayı tanıyabiliyor.
