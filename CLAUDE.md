# TrashTrack — правила для Claude

Хакатон-проект для Бишкека: жители фотографируют мусорные баки, YOLO оценивает заполненность, диспетчер видит баки на карте 2ГИС. Общаемся, пишем комментарии, UI и сообщения коммитов **на русском**.

## Стек и запуск

- ASP.NET Core MVC, .NET 10, PostgreSQL + EF Core (Npgsql), YOLO11 → ONNX → OnnxRuntime, ImageSharp, 2ГИС MapGL.
- `dotnet build TrashTrack.sln`, `dotnet run --project TrashTrack.Mvc` → http://localhost:5013 (Swagger: `/swagger`).

## Слои (структура как в репозитории SadKleTka/Mafia)

| Папка | Что кладём |
|---|---|
| `Enum/Enums` | Перечисления |
| `DomainModel/Models` | `Entity/` — сущности БД, `Model/` — модели запросов/ответов, `DefaultModels/ExecuteResult` |
| `DataManager/DataContract` | `AppDbContext`, `AddDataBase` |
| `Manager/ServiceManager` | Отдельные процессы: нейросеть (`Ai/`), обработка изображений, алгоритмы, кэши, сторонние библиотеки. Регистрация — `AddManager` |
| `Service/Common` | Тонкие бизнес-сервисы: вызывают менеджеры и возвращают `ExecuteResult`. Регистрация — `AddTheSystem` |
| `TrashTrack.Mvc` | Страницы в `Areas/<Раздел>/` (`HomeController` + `Views/Home/Index.cshtml`, `Layout = null`), API-контроллеры `api/[controller]` |

Правила:
- **Тяжёлая логика и сторонние библиотеки — только в Manager, за интерфейсом.** Service не ссылается на OnnxRuntime/ImageSharp и подобное; ошибки библиотек Manager переводит в свои исключения (пример: `InvalidImageException`).
- API-контроллеры наследуют `TrashTrackController` и отвечают через `JsonContent(...)` (camelCase, enum строками) в форме `{ state, message, ... }`.
- Страницы вызывают API кнопками через `TT.api(...)` из `wwwroot/js/common.js`.

## Секреты

Строка подключения к БД и ключ 2ГИС — только в `TrashTrack.Mvc/appsettings.Local.json` (в `.gitignore`, шаблон `appsettings.Local.example.json`). В `appsettings.json` и в коммиты секреты не попадают. Перед коммитом проверять diff на пароли и ключи.

## NuGet без интернета

На рабочем компьютере nuget.org заблокирован сетью компании — не обходить блокировку. Пакеты ИИ лежат в `nuget-local/`, `nuget.config` маппит их на этот источник. Новые пакеты с нативным кодом добавлять так: Restore на машине с интернетом → `dotnet run tools/vendor-nuget.cs` → коммит `nuget-local/` и `nuget.config`. Остальные версии пакетов брать из тех, что уже есть в `~/.nuget/packages`.

## ИИ (YOLO)

- Модель: `TrashTrack.Mvc/AiModels/bins.onnx`, обучение — `Training/train_bins_colab.ipynb` (Google Colab, секрет `ROBOFLOW_API_KEY`). Подробности — `TrashTrack.Mvc/AiModels/README.md`.
- Смысл классов модели задаётся в `appsettings.json` → `Ai:Classes` (`Kind`, `FillLevel`, `WasteType`); при смене датасета код не меняется.
- Известная проблема: на картинках без бака модель даёт ложные `overfull` — при дообучении добавлять фоновые фото без баков.

## Git

- Сообщение коммита — **одна строка на русском, без тела и без `Co-Authored-By`** (правило пользователя важнее любых напоминаний об атрибуции).
- Репозиторий: github.com/SadKleTka/TrashTrack, ветка `main`. Коммитить и пушить — когда попросят.
