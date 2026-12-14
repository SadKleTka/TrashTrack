# TrashTrack

Хакатон-проект для Бишкека: жители и городские камеры фотографируют контейнерные площадки, нейросеть (YOLO) оценивает заполненность, а водитель мусоровоза Тазалыка видит полные баки на карте 2ГИС и маршрут объезда до полигона.

## Стек

ASP.NET Core MVC (.NET 10), PostgreSQL + EF Core, JWT, YOLO11 → ONNX → OnnxRuntime, ImageSharp, 2ГИС MapGL + Routing API + Places API.

## Структура

| Папка | Что внутри |
|---|---|
| `Enum/Enums` | Перечисления |
| `DomainModel/Models` | `Entity/` (User, Bin, BinReport), `Model/` (запросы/ответы), `DefaultModels/` |
| `DataManager/DataContract` | `AppDbContext`, миграции, подключение к PostgreSQL |
| `Security/Authentication` | JWT: настройки, генератор токена, `AddAuthenticationModule` |
| `Manager/ServiceManager` | `Ai/` YOLO, `Photo/` EXIF и хранение фото, `TwoGis/` ссылки, поиск и маршруты 2ГИС, `Routing/` оптимизатор объезда, `Geo/` расстояния |
| `Service/Common` | Бизнес-сервисы: `Analysis`, `Auth`, `Report`, `Bins`, `Route`; регистрация — `AddTheSystem` |
| `TrashTrack.Mvc` | Сайт: Areas (страницы), API-контроллеры `api/[controller]` |
| `Training` | Ноутбук Colab для обучения YOLO |

## Страницы

| Адрес | Для кого | Что делает |
|---|---|---|
| `/Report/Home/Index` | жители | **Камера**: фото прямо сейчас, место — геолокация телефона. **Загрузка**: готовое фото + ссылка 2ГИС, геометка фото сверяется с местом |
| `/CityCamera/Home/Index` | демо | Телефон изображает муниципальную камеру: кадр в ИИ каждые 2–8 с, бак заполнился → отчёт в Тазалык сам |
| `/Map/Home/Index` | сотрудники Тазалыка | Полные баки каплями на карте, маршрут до бака, объезд всех полных до полигона ТБО, «Вывезено» |
| `/AuthLogin/Home/Index`, `/AuthRegister/Home/Index` | сотрудники | Вход и регистрация по коду сотрудника |
| `/Analysis/Home/Index` | все | ИИ-анализ любого фото с рамками |

## Как фото попадает на карту

1. Это фото ещё не присылали (SHA-256).
2. Место: камера — геолокация точнее `Reports:MaxGpsAccuracyMeters` (100 м); загрузка — в фото есть геометка, она не дальше `MaxPhotoDistanceMeters` (150 м) от точки из ссылки 2ГИС, фото не старше `MaxPhotoAgeHours` (48 ч).
3. Точка в черте Бишкека.
4. ИИ видит контейнер для мусоровоза или кучу мусора. Урны (класс `urn`) отклоняются: их выносят руками.
5. Справочно: есть ли рядом мусорные контейнеры в 2ГИС.
6. Фото ближе `MergeRadiusMeters` (30 м) к известной площадке обновляет её, иначе появляется новая.

Маршрут объезда: порядок считает `RouteOptimizer` (жадный старт + 2-opt, переполненные баки раньше), линию по дорогам строит Routing API 2ГИС отрезками. Старт — геолокация водителя или автобаза Тазалыка (`Routing:Depot`), финиш — полигон ТБО (`Routing:Landfill`).

## Запуск

1. Скопируйте `TrashTrack.Mvc/appsettings.Local.example.json` в `appsettings.Local.json` и впишите строку подключения к PostgreSQL, ключ 2ГИС, `Jwt:Key` (случайная строка от 32 символов) и `Auth:EmployeeCode` (код, который Тазалык выдаёт сотрудникам для регистрации). Этот файл в git не попадает.
2. Модель уже лежит в `TrashTrack.Mvc/AiModels/bins.onnx` (как дообучить — `TrashTrack.Mvc/AiModels/README.md`).
3. `dotnet run --project TrashTrack.Mvc` → http://localhost:5013. Таблицы БД создаются сами при старте (миграции EF).

### Камера с телефона

Браузер даёт камеру и геолокацию только по **https** (или на localhost). Самый простой способ открыть сайт с телефона:

```bash
cloudflared tunnel --url http://localhost:5013
```

Он напечатает адрес `https://….trycloudflare.com` — откройте его на телефоне.

## Компьютер без доступа к nuget.org

Пакеты ИИ (OnnxRuntime, ImageSharp) можно положить в репозиторий. На машине, где Restore прошёл (macOS, Windows, Linux), из корня репозитория:

```bash
dotnet run tools/vendor-nuget.cs
git add -A && git commit -m "Локальные NuGet-пакеты для ИИ" && git push
```

Скрипт копирует пакеты со всеми зависимостями в `nuget-local/` и пишет `nuget.config`, который берёт их оттуда. Пакеты больше 95 МБ (OnnxRuntime) обрезаются: остаются нативные библиотеки только для Windows, macOS и Linux, подпись снимается — так файл влезает в GitHub без Git LFS. Если даже после обрезки файл больше 95 МБ, скрипт попросит поставить Git LFS. На другой машине достаточно `git pull` и Restore.

Swagger: `/swagger`.
