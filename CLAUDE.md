# TrashTrack — правила для Claude

Хакатон-проект для Бишкека: жители и городские камеры фотографируют контейнерные площадки, YOLO оценивает заполненность, водитель мусоровоза Тазалыка (только сотрудники, вход по JWT) видит полные баки на карте 2ГИС, график подворового вывоза в этом месте и маршрут объезда до полигона. Что умеет сайт, страницы и API — в `README.md`. Общаемся, пишем комментарии, UI и сообщения коммитов **на русском**.

## Стек и запуск

- ASP.NET Core MVC, .NET 10, PostgreSQL + EF Core (Npgsql), JWT + BCrypt, YOLO11 → ONNX → OnnxRuntime, ImageSharp, 2ГИС MapGL + Routing API + Places API (поиск и обратный геокодер — район и жилмассив точки).
- `dotnet build TrashTrack.sln`, `dotnet run --project TrashTrack.Mvc` → http://localhost:5013 (Swagger: `/swagger`).
- Камера и геолокация в браузере работают только по https: для телефона — `cloudflared tunnel --url http://localhost:5013`.
- Деплой — Docker на Render (`Dockerfile`, `render.yaml`), БД на Neon. Секреты на Render — переменные окружения `ConnectionStrings__DefaultConnection`, `TwoGis__ApiKey`, `Jwt__Key`, `Auth__EmployeeCode`; `appsettings.Local.json` в образ не попадает. Новый проект в решении — добавить его `.csproj` в шаг restore в `Dockerfile`. Диск контейнера временный: всё, что должно сохраняться, — только в БД.

## Слои (структура как в репозитории SadKleTka/Mafia)

| Папка | Что кладём |
|---|---|
| `Enum/Enums` | Перечисления |
| `DomainModel/Models` | `Entity/` — сущности БД, `Model/<Раздел>/` — модели запросов/ответов, `DefaultModels/` — `ExecuteResult` и `DataExecuteResult<T>` (результат с данными) |
| `DataManager/DataContract` | `AppDbContext`, `AddDataBase`, `Migrations/` (применяются при старте сайта) |
| `Security/Authentication` | JWT (как в Мафии): `JwtOptions`, `JwtTokenGenerator`, `AddAuthenticationModule` |
| `Manager/ServiceManager` | Отдельные процессы: нейросеть и чтение картинок (`Ai/`, ошибки ImageSharp → `InvalidImageException` в `ImageLoader`), EXIF и хранение фото в БД (`Photo/`: уменьшение до 1600 px, JPEG без EXIF, таблица `PhotoFile`), 2ГИС (`TwoGis/`: ссылки, поиск, район точки, маршруты), оптимизатор объезда (`Routing/`), график подворового вывоза Тазалыка из поста мэрии (`Schedule/tazalyk-schedule.json`, правится без кода), `Geo/`. Регистрация — `AddManager` |
| `Service/Common` | Тонкие бизнес-сервисы `Analysis`, `Auth`, `Report`, `Bins`, `Route`, `Schedule`, `Photo`: вызывают менеджеры и возвращают `ExecuteResult`. Регистрация — `AddTheSystem` |
| `TrashTrack.Mvc` | Страницы в `Areas/<Раздел>/` (`HomeController` + `Views/Home/Index.cshtml`, `Layout = null`), API-контроллеры `api/[controller]` |

Правила:
- **Тяжёлая логика и сторонние библиотеки — только в Manager, за интерфейсом.** Service не ссылается на OnnxRuntime/ImageSharp и подобное; ошибки библиотек Manager переводит в свои исключения (пример: `InvalidImageException`).
- API-контроллеры наследуют `TrashTrackController` и отвечают через `JsonContent(...)` (camelCase, enum строками) в форме `{ state, message, ... }`. Присланное фото проверяет `CheckPhoto(...)` оттуда же (до 10 МБ, jpg/png/webp/bmp).
- Схема БД меняется только миграцией: `dotnet ef migrations add <Имя> --project DataManager/DataContract --startup-project TrashTrack.Mvc` (перед этим остановить запущенный сайт — он держит dll). Применяется сама при старте.
- Страницы вызывают API кнопками через `TT.api(...)` из `wwwroot/js/common.js` (сам подставляет JWT из localStorage `tt_jwt`). Каркас страницы — общие партиалы `Areas/_Head.cshtml` (шрифт, стили), `_Header.cshtml` (меню, вход/профиль, мобильное меню; активный пункт — `ViewData["Nav"]`) и `_Footer.cshtml`. Иконки — спрайт `wwwroot/images/icons.svg` (`<svg class="ic"><use href="/images/icons.svg#i-camera"/></svg>`, в JS — `TT.icon("camera")`), иллюстрации — `wwwroot/images/art/*.svg`. Дизайн — «фисташковый» стиль из макета Figma (TrashTrack · Фисташковый стиль · ПК и телефон): кремовый фон, фисташковые плитки с волнами (`.tile`), тёмно-зелёные кнопки, внизу холмы с баком; все цвета (переменные в `:root`) и компоненты — в `wwwroot/css/app.css`.
- Страницы и API только для сотрудников: `[Authorize]` на контроллере + `TT.requireAuth()` на странице. Регистрация — по коду `Auth:EmployeeCode`. Без входа открыты только `Report`, `Analysis`, `Schedule`, `Auth` (вход и регистрация), `Map/config` и `Photo` (тег img не шлёт JWT, номер фото — случайный GUID).
- Не называть папку `Bin` (на Windows совпадает с выходной `bin/` и выпадает из сборки и git) — пишем `Bins`. Папку контроллера не называть `Route` (конфликт с `[Route]`) — `Routes`.

## Секреты

Строка подключения к БД, ключ 2ГИС, `Jwt:Key` и `Auth:EmployeeCode` — только в `TrashTrack.Mvc/appsettings.Local.json` (на Render — переменные окружения) (в `.gitignore`, шаблон `appsettings.Local.example.json`). В `appsettings.json` и в коммиты секреты не попадают. Перед коммитом проверять diff на пароли и ключи.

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
