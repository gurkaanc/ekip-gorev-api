# Ekip Görev API'si

Küçük bir yazılım ekibinin görevlerini takip ettiği REST API. C# / .NET 10 Web API, Entity Framework Core ve SQLite ile yazıldı. Intellium backend staj vaka çalışmasıdır. .NET ile ilk projelerimden biridir.

Tasarım kararları ve düşünme sorusunun yanıtı: [KARARLAR.md](KARARLAR.md)

## Gereksinim

Yalnızca [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). Ayrı bir veritabanı sunucusu gerekmez.

## Kurulum ve çalıştırma

```bash
git clone <depo-adresi>
cd <depo-klasörü>
dotnet restore
dotnet run --project src/EkipGorev.Api
```

- Swagger: http://localhost:5080/swagger
- Hazır istekler: [istekler.http](istekler.http) (VS Code "REST Client" eklentisi veya Visual Studio)

İlk açılışta `src/EkipGorev.Api/ekipgorev.db` dosyası ve dört kullanıcı oluşturulur. Sıfırlamak için uygulamayı durdurup `ekipgorev.db*` dosyalarını silin.

## Farklı kullanıcılarla istek atma

Her `/api` isteğinde `X-User-Id` başlığı zorunludur. Yoksa veya kullanıcı bulunamazsa `401` döner.

| Id | Kullanıcı | Rol |
|----|-----------|-----|
| 1 | Ayşe | Yönetici |
| 2 | Mehmet | Üye |
| 3 | Zeynep | Üye |
| 4 | Can | Üye |

```bash
curl http://localhost:5080/api/tasks -H "X-User-Id: 2"
```

Swagger'da sağ üstteki **Authorize** düğmesine Id'yi yazın.

## Adresler

| Metot | Adres | Açıklama |
|-------|-------|----------|
| GET | `/api/users` | Kullanıcılar |
| GET | `/api/tasks?status=&assigneeId=&page=1&pageSize=20` | Sayfalı ve filtreli liste (`pageSize` en fazla 100) |
| GET | `/api/tasks/{id}` | Görev ve alt görevleri |
| POST | `/api/tasks` | Görev oluştur (`title`, `assigneeId`, `priority`, `dueDate`) |
| PUT | `/api/tasks/{id}` | Görevi güncelle (aynı alanlar, hepsi zorunlu) |
| DELETE | `/api/tasks/{id}` | Görevi sil |
| PUT | `/api/tasks/{id}/status` | Durum değiştir (`status`: `ToDo`, `InProgress`, `Done`) |
| GET | `/api/tasks/{id}/history` | Durum geçmişi |
| POST | `/api/tasks/{id}/subtasks` | Alt görev ekle (`title`) |
| POST | `/api/tasks/{id}/subtasks/{subTaskId}/complete` | Alt görevi tamamla |
| GET | `/api/reports/workload` | İş yükü raporu |

`priority`: `Low`, `Medium`, `High`. `dueDate`: `YYYY-AA-GG`.

## Hata cevapları

Hatalar `application/problem+json` biçimindedir. `code` alanı hatanın türünü, `detail` nedenini anlatır.

```json
{
  "title": "İş kuralı ihlali",
  "status": 409,
  "detail": "Tamamlanmamış alt görevi olan görev Done yapılamaz.",
  "code": "incomplete_subtasks"
}
```

| Kod | Ne zaman |
|-----|----------|
| 400 | Eksik veya geçersiz alan, olmayan kullanıcıya atama |
| 401 | `X-User-Id` yok veya kullanıcı bulunamadı |
| 403 | Başkasının görevinin durumunu değiştirmek |
| 404 | Görev veya alt görev yok |
| 409 | İş kuralı ihlali (sıra, alt görev, 3 görev sınırı) |

## Testler

```bash
dotnet test
```

- `TaskRulesTests`: iş kuralları, veritabanı olmadan.
- `ApiTests`: geçici bir SQLite dosyasıyla uçtan uca; eşzamanlı başlatma senaryosu dahil.

## Örnek veri ve süre ölçümü

```bash
dotnet run --project src/EkipGorev.Api -- seed 10000
```

Mevcut veritabanına 10.000 görev ekler, raporu 20 kez çalıştırıp ortanca süreyi yazar ve çıkar. Bu veri 3 aktif görev sınırına uymaz.
