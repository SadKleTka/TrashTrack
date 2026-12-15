# TrashTrack — правила для Claude

Хакатон-проект для Бишкека: жители и городские камеры фотографируют контейнерные площадки, YOLO оценивает заполненность, водитель мусоровоза Тазалыка (только сотрудники, вход по JWT) видит полные баки на карте 2ГИС и маршрут объезда до полигона. Общаемся, пишем комментарии, UI и сообщения коммитов **на русском**.

## Стек и запуск

- ASP.NET Core MVC, .NET 10, PostgreSQL + EF Core (Npgsql), JWT + BCrypt, YOLO11 → ONNX → OnnxRuntime, ImageSharp, 2ГИС MapGL + Routing API + Places API.
- `dotnet build TrashTrack.sln`, `dotnet run --project TrashTrack.Mvc` → http://localhost:5013 (Swagger: `/swagger`).
- Камера и геолокация в браузере работают только по https: для телефона — `cloudflared tunnel --url http://localhost:5013`.

## Слои (структура как в репозитории SadKleTka/Mafia)

| Папка | Что кладём |
|---|---|
| `Enum/Enums` | Перечисления |
| `DomainModel/Models` | `Entity/` — сущности БД, `Model/` — модели запросов/ответов, `DefaultModels/ExecuteResult` |
| `DataManager/DataContract` | `AppDbContext`, `AddDataBase`, `Migrations/` (применяются при старте сайта) |
| `Security/Authentication` | JWT (как в Мафии): `JwtOptions`, `JwtTokenGenerator`, `AddAuthenticationModule` |
| `Manager/ServiceManager` | Отдельные процессы: нейросеть (`Ai/`), EXIF и хранение фото (`Photo/`), 2ГИС (`TwoGis/`: ссылки, поиск, маршруты), оптимизатор объезда (`Routing/`), график подворового вывоза Тазалыка из поста мэрии (`Schedule/tazalyk-schedule.json`, правится без кода), `Geo/`. Регистрация — `AddManager` |
| `Service/Common` | Тонкие бизнес-сервисы: вызывают менеджеры и возвращают `ExecuteResult`. Регистрация — `AddTheSystem` |
| `TrashTrack.Mvc` | Страницы в `Areas/<Раздел>/` (`HomeController` + `Views/Home/Index.cshtml`, `Layout = null`), API-контроллеры `api/[controller]` |

Правила:
- **Тяжёлая логика и сторонние библиотеки — только в Manager, за интерфейсом.** Service не ссылается на OnnxRuntime/ImageSharp и подобное; ошибки библиотек Manager переводит в свои исключения (пример: `InvalidImageException`).
- API-контроллеры наследуют `TrashTrackController` и отвечают через `JsonContent(...)` (camelCase, enum строками) в форме `{ state, message, ... }`.
- Страницы вызывают API кнопками через `TT.api(...)` из `wwwroot/js/common.js` (сам подставляет JWT из localStorage `tt_jwt`). Шапка — общая `Areas/_Header.cshtml`, активный пункт — `ViewData["Nav"]`.
- Страницы и API только для сотрудников: `[Authorize]` на контроллере + `TT.requireAuth()` на странице. Регистрация — по коду `Auth:EmployeeCode`.
- Не называть папку `Bin` (на Windows совпадает с выходной `bin/` и выпадает из сборки и git) — пишем `Bins`. Папку контроллера не называть `Route` (конфликт с `[Route]`) — `Routes`.

## Секреты

Строка подключения к БД, ключ 2ГИС, `Jwt:Key` и `Auth:EmployeeCode` — только в `TrashTrack.Mvc/appsettings.Local.json` (в `.gitignore`, шаблон `appsettings.Local.example.json`). В `appsettings.json` и в коммиты секреты не попадают. Перед коммитом проверять diff на пароли и ключи.

## NuGet без интернета

На рабочем компьютере nuget.org заблокирован сетью компании — не обходить блокировку. Пакеты ИИ лежат в `nuget-local/`, `nuget.config` маппит их на этот источник. Новые пакеты с нативным кодом добавлять так: Restore на машине с интернетом → `dotnet run tools/vendor-nuget.cs` → коммит `nuget-local/` и `nuget.config`. Остальные версии пакетов брать из тех, что уже есть в `~/.nuget/packages`.

## ИИ (YOLO)

- Модель: `TrashTrack.Mvc/AiModels/bins.onnx`, обучение — `Training/train_bins_colab.ipynb` (Google Colab, секрет `ROBOFLOW_API_KEY`). Подробности — `TrashTrack.Mvc/AiModels/README.md`.
- Смысл классов модели задаётся в `appsettings.json` → `Ai:Classes` (`Kind`, `FillLevel`, `WasteType`); при смене датасета код не меняется.
- Ноутбук дообучения собирает ~6 тыс. фото: Roboflow (старый датасет + ещё 7), GBS с Zenodo, фон из COCO. Классы: `empty, low, half, high, full, overfull, bin, urn, garbage`. `urn` — урна, мусоровоз к ней не едет (`Kind: Urn`).
- Текущая модель (15.12.2026, YOLO11s, ~6 тыс. фото): mAP50 0.735, ложных баков на посторонних фото нет; слабые классы — `high` и `urn`, закрытый бак с мусором сверху видит как `empty`.

## Git

- Сообщение коммита — **одна строка на русском, без тела и без `Co-Authored-By`** (правило пользователя важнее любых напоминаний об атрибуции).
- Репозиторий: github.com/SadKleTka/TrashTrack, ветка `main`. Коммитить и пушить — когда попросят.
