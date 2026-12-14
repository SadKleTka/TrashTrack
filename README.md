# TrashTrack

Хакатон-проект для Бишкека: жители фотографируют мусорные баки, нейросеть (YOLO) оценивает заполненность и находит мусор рядом, диспетчер видит баки на карте 2ГИС.

## Стек

ASP.NET Core MVC (.NET 10), PostgreSQL + EF Core, YOLO11 → ONNX → OnnxRuntime, 2ГИС MapGL.

## Структура

| Папка | Что внутри |
|---|---|
| `Enum/Enums` | Перечисления |
| `DomainModel/Models` | Сущности и модели запросов/ответов |
| `DataManager/DataContract` | `AppDbContext`, подключение к PostgreSQL |
| `Manager/ServiceManager` | Движки: YOLO-детектор (`Ai/`) |
| `Service/Common` | Бизнес-сервисы, `AddTheSystem` |
| `TrashTrack.Mvc` | Сайт: Areas (страницы), API-контроллеры `api/[controller]` |
| `Training` | Ноутбук Colab для обучения YOLO |

## Запуск

1. Скопируйте `TrashTrack.Mvc/appsettings.Local.example.json` в `appsettings.Local.json` и впишите строку подключения к PostgreSQL и ключ 2ГИС (демо-ключ: platform.2gis.ru). Этот файл в git не попадает.
2. Положите обученную модель в `TrashTrack.Mvc/AiModels/bins.onnx` (см. `TrashTrack.Mvc/AiModels/README.md`).
3. `dotnet run --project TrashTrack.Mvc` → http://localhost:5013

## Компьютер без доступа к nuget.org

Пакеты ИИ (OnnxRuntime, ImageSharp) можно положить в репозиторий. На машине, где Restore прошёл (macOS, Windows, Linux), из корня репозитория:

```bash
dotnet run tools/vendor-nuget.cs
git add -A && git commit -m "Локальные NuGet-пакеты для ИИ" && git push
```

Скрипт копирует пакеты со всеми зависимостями в `nuget-local/` и пишет `nuget.config`, который берёт их оттуда. Пакеты больше 95 МБ (OnnxRuntime) обрезаются: остаются нативные библиотеки только для Windows, macOS и Linux, подпись снимается — так файл влезает в GitHub без Git LFS. Если даже после обрезки файл больше 95 МБ, скрипт попросит поставить Git LFS. На другой машине достаточно `git pull` и Restore.

Страницы: `/MainMenu/Home/Index`, `/Analysis/Home/Index` (ИИ-анализ фото), `/Map/Home/Index`, Swagger: `/swagger`.
