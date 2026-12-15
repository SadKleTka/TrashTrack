using System.Security.Cryptography;
using DataManager.DataContract;
using DomainModel.Models.Model.Analysis;
using DomainModel.Models.Model.Geo;
using DomainModel.Models.Model.Photo;
using DomainModel.Models.Model.Report;
using Enum.Enums;
using Manager.ServiceManager.Ai;
using Manager.ServiceManager.Geo;
using Manager.ServiceManager.Photo;
using Manager.ServiceManager.TwoGis;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Models.DefaultModels;
using Service.Common.Analysis;
using Service.Common.Bins;
using Service.Common.Schedule;
using BinEntity = DomainModel.Models.Entity.Bin;
using BinReportEntity = DomainModel.Models.Entity.BinReport;

namespace Service.Common.Report;

/// <summary>
/// Приём фото площадок. Проверки идут по порядку; первая проваленная отклоняет фото:
/// 1) фото ещё не присылали; 2) место и время съёмки; 3) точка в Бишкеке; 4) ИИ видит контейнер или кучу мусора.
/// Прошло всё — фото сохраняется, площадка появляется (или обновляется) на карте мусоровоза.
/// </summary>
public class ReportService : IReportService
{
    private readonly AppDbContext _context;
    private readonly IAnalysisService _analysisService;
    private readonly IPhotoInspector _photoInspector;
    private readonly IPhotoStorage _photoStorage;
    private readonly ITwoGisLinkResolver _linkResolver;
    private readonly ITwoGisCatalog _catalog;
    private readonly IScheduleService _schedule;
    private readonly ReportOptions _options;

    public ReportService(AppDbContext context, IAnalysisService analysisService, IPhotoInspector photoInspector,
        IPhotoStorage photoStorage, ITwoGisLinkResolver linkResolver, ITwoGisCatalog catalog, IScheduleService schedule,
        IOptions<ReportOptions> options)
    {
        _schedule = schedule;
        _context = context;
        _analysisService = analysisService;
        _photoInspector = photoInspector;
        _photoStorage = photoStorage;
        _linkResolver = linkResolver;
        _catalog = catalog;
        _options = options.Value;
    }

    /// <summary>
    /// Проверить фото по порядку и отметить площадку на карте или отказать с причиной
    /// </summary>
    public async Task<DataExecuteResult<ReportResult>> Submit(ReportSubmission submission, CancellationToken cancellationToken = default)
    {
        var result = new ReportResult();
        var checks = result.Checks;

        try
        {
            var hash = Convert.ToHexString(SHA256.HashData(submission.Photo)).ToLowerInvariant();
            if (await _context.BinReports.AnyAsync(r => r.PhotoHash == hash, cancellationToken))
                throw new Rejected("Повтор", "Это фото уже присылали", "409");
            checks.Add(Passed("Повтор", "Фото прислали впервые"));

            var metadata = ReadMetadata(submission.Photo);
            var (place, distance) = submission.Source == ReportSource.Upload
                ? await CheckUploadPlace(submission, metadata, checks, cancellationToken)
                : CheckCameraPlace(submission, checks);

            if (!InsideCity(place))
                throw new Rejected("Город", "Точка за пределами Бишкека");

            checks.Add(await TwoGisContainersNearby(place, cancellationToken));

            // 4. ИИ: на фото должен быть контейнер, который вывозит мусоровоз, или куча мусора
            var ai = await CheckAi(submission.Photo, cancellationToken);
            result.Analysis = ai;
            if (!ai.NeedsTruck)
                throw new Rejected("ИИ", ai.UrnCount > 0
                    ? "На фото урна — её выносят вручную до ближайшего контейнера, мусоровоз к ней не едет"
                    : "ИИ не нашёл на фото мусорный контейнер или кучу мусора. Сфотографируйте контейнерную площадку целиком");
            checks.Add(Passed("ИИ", ai.Summary));

            // Всё проверено: сохраняем фото и отмечаем площадку на карте
            var photoUrl = await _photoStorage.SaveAsync(submission.Photo, submission.Extension, cancellationToken);
            var now = DateTime.UtcNow;

            var (bin, binDistance) = await FindNearestBin(place, cancellationToken);
            if (bin == null)
            {
                bin = new BinEntity { Latitude = place.Latitude, Longitude = place.Longitude, CreatedAt = now };
                _context.Bins.Add(bin);
                result.IsNewBin = true;
                checks.Add(Info("Площадка", "Новая площадка — появилась на карте мусоровоза"));
            }
            else
            {
                checks.Add(Info("Площадка", $"Площадка уже на карте ({FormatDistance(binDistance)} отсюда), фото добавлено к ней"));
            }

            // Район и жилмассив по 2ГИС → график подворового вывоза и когда здесь вывозили
            await _schedule.FillArea(bin, cancellationToken);
            var schedule = _schedule.ForBin(bin);
            if (schedule != null)
                checks.Add(Info("График Тазалыка", schedule.Text));
            if (!result.IsNewBin)
                checks.Add(Info("Последний вывоз", bin.CollectedAt is { } collectedAt
                    ? $"Водитель отметил вывоз {FormatAge(now - collectedAt)} назад"
                    : "Отметок о вывозе этой площадки ещё нет"));

            bin.Status = ai.Status;
            bin.FillLevel = ai.FillLevel;
            bin.HasGarbageNearby = ai.HasGarbageNearby;
            bin.Summary = Truncate(ai.Summary);
            bin.LastPhotoUrl = photoUrl;
            bin.LastReportAt = now;
            bin.ReportsCount++;

            _context.BinReports.Add(new BinReportEntity
            {
                Bin = bin,
                Source = submission.Source,
                PhotoUrl = photoUrl,
                PhotoHash = hash,
                Latitude = place.Latitude,
                Longitude = place.Longitude,
                GpsAccuracy = submission.Accuracy,
                PhotoLatitude = metadata.Location?.Latitude,
                PhotoLongitude = metadata.Location?.Longitude,
                DistanceMeters = distance,
                TakenAt = metadata.TakenAt,
                FillLevel = ai.FillLevel,
                Status = ai.Status,
                HasGarbageNearby = ai.HasGarbageNearby,
                Summary = Truncate(ai.Summary),
                CreatedAt = now
            });
            await _context.SaveChangesAsync(cancellationToken);

            result.Accepted = true;
            result.Bin = BinService.ToView(bin, schedule);
            var message = !result.Bin.NeedsPickup
                ? "Спасибо! Бак пока не полный — мусоровоз не нужен, но площадка обновлена на карте"
                : schedule?.Today switch
                {
                    true => "Спасибо! Сегодня день вывоза по графику — площадка добавлена в маршрут мусоровоза",
                    false => "Спасибо! По графику машина здесь не сегодня — заявка на внеплановый вывоз передана водителю",
                    null => "Спасибо! Площадка отмечена на карте мусоровоза"
                };
            return new(message, ExecuteState.OK, "200", result);
        }
        catch (Rejected rejected)
        {
            checks.Add(new ReportCheck(rejected.Check, CheckState.Failed, rejected.Message));
            return new(rejected.Message, ExecuteState.Error, rejected.Code, result);
        }
    }

    /// <summary>
    /// Готовое фото: место — точка из ссылки 2ГИС, геометка фото должна быть рядом с ней, фото — свежим
    /// </summary>
    private async Task<(GeoPoint Place, double? Distance)> CheckUploadPlace(ReportSubmission submission, PhotoMetadata metadata,
        List<ReportCheck> checks, CancellationToken cancellationToken)
    {
        GeoPoint place;
        try
        {
            place = await _linkResolver.ResolveAsync(submission.TwoGisLink ?? string.Empty, cancellationToken);
        }
        catch (TwoGisException ex)
        {
            throw new Rejected("Ссылка 2ГИС", ex.Message, "400");
        }
        checks.Add(Passed("Ссылка 2ГИС", $"Точка {place}"));

        double? distance = null;
        if (metadata.Location == null)
        {
            if (_options.RequirePhotoLocation)
                throw new Rejected("Геометка фото",
                    "В фото нет геометки, поэтому нельзя проверить, что оно сделано в этом месте. " +
                    "Включите геолокацию в настройках камеры телефона и отправьте оригинал фото (мессенджеры стирают геометку) " +
                    "или сфотографируйте бак через вкладку «Камера».");
            checks.Add(Info("Геометка фото", "Геометки нет, место не проверено"));
        }
        else
        {
            distance = GeoMath.DistanceMeters(metadata.Location, place);
            if (distance > _options.MaxPhotoDistanceMeters)
                throw new Rejected("Геометка фото",
                    $"Фото сделано в {FormatDistance(distance.Value)} от точки из ссылки (можно не дальше {_options.MaxPhotoDistanceMeters:0} м). " +
                    "Укажите в 2ГИС то место, где стоят баки на фото.");
            checks.Add(Passed("Геометка фото", $"Фото сделано в {FormatDistance(distance.Value)} от точки из ссылки"));
        }

        if (metadata.TakenAt == null)
        {
            checks.Add(Info("Время съёмки", "В фото нет даты съёмки"));
        }
        else
        {
            var age = DateTime.UtcNow - metadata.TakenAt.Value;
            if (age.TotalHours > _options.MaxPhotoAgeHours)
                throw new Rejected("Время съёмки",
                    $"Фото сделано {FormatAge(age)} назад, а нужно не старше {_options.MaxPhotoAgeHours:0} ч: заполненность бака меняется каждый день");
            checks.Add(Passed("Время съёмки", age.TotalMinutes < 0 ? "Только что" : $"{FormatAge(age)} назад"));
        }

        return (place, distance);
    }

    /// <summary>
    /// Снято камерой прямо сейчас: место — геолокация телефона (или место городской камеры)
    /// </summary>
    private (GeoPoint Place, double? Distance) CheckCameraPlace(ReportSubmission submission, List<ReportCheck> checks)
    {
        if (submission.Latitude == null || submission.Longitude == null)
            throw new Rejected("Геолокация", "Нет геолокации: разрешите сайту доступ к местоположению", "400");

        var place = new GeoPoint(submission.Latitude.Value, submission.Longitude.Value);
        if (submission.Source == ReportSource.Camera && submission.Accuracy > _options.MaxGpsAccuracyMeters)
            throw new Rejected("Геолокация",
                $"Геолокация неточная (±{submission.Accuracy:0} м, нужно не хуже ±{_options.MaxGpsAccuracyMeters:0} м). Выйдите на открытое место и попробуйте ещё раз");

        checks.Add(Passed("Геолокация", submission.Source == ReportSource.CityCamera
            ? $"Камера стоит в точке {place}"
            : $"Телефон в точке {place}" + (submission.Accuracy != null ? $", точность ±{submission.Accuracy:0} м" : "")));
        checks.Add(Passed("Время съёмки", "Снято камерой прямо сейчас"));
        return (place, null);
    }

    /// <summary>
    /// Прочитать EXIF; не картинка — отказ с кодом 415
    /// </summary>
    private PhotoMetadata ReadMetadata(byte[] photo)
    {
        try
        {
            return _photoInspector.Read(photo);
        }
        catch (InvalidImageException ex)
        {
            throw new Rejected("Фото", ex.Message, "415");
        }
    }

    /// <summary>
    /// Прогнать фото через ИИ; модель не ответила — отказ
    /// </summary>
    private async Task<AnalysisResult> CheckAi(byte[] photo, CancellationToken cancellationToken)
    {
        using var stream = new MemoryStream(photo, writable: false);
        var analysis = await _analysisService.AnalyzePhoto(stream, cancellationToken);
        if (!analysis.IsOK || analysis.Data == null)
            throw new Rejected("ИИ", analysis.Message, analysis.MessageCode == "415" ? "415" : "503");
        return analysis.Data;
    }

    /// <summary>
    /// Справочно: знает ли 2ГИС о контейнерах в этом месте. На решение не влияет — в 2ГИС отмечены не все
    /// </summary>
    private async Task<ReportCheck> TwoGisContainersNearby(GeoPoint place, CancellationToken cancellationToken)
    {
        try
        {
            var container = await _catalog.FindNearestContainerAsync(place, _options.TwoGisContainerRadiusMeters, cancellationToken);
            return Info("Контейнеры в 2ГИС", container is { } c
                ? $"Рядом отмечено «{c.Name}», {FormatDistance(c.DistanceMeters)}"
                : $"В радиусе {_options.TwoGisContainerRadiusMeters:0} м контейнеры в 2ГИС не отмечены");
        }
        catch (TwoGisException ex)
        {
            return Info("Контейнеры в 2ГИС", ex.Message);
        }
    }

    /// <summary>
    /// Ближайшая площадка в радиусе MergeRadiusMeters: сначала грубо прямоугольником в БД, потом точно
    /// </summary>
    private async Task<(BinEntity? Bin, double Distance)> FindNearestBin(GeoPoint place, CancellationToken cancellationToken)
    {
        var (dLat, dLon) = GeoMath.DegreesAround(place, _options.MergeRadiusMeters);
        var candidates = await _context.Bins
            .Where(b => b.Latitude >= place.Latitude - dLat && b.Latitude <= place.Latitude + dLat &&
                        b.Longitude >= place.Longitude - dLon && b.Longitude <= place.Longitude + dLon)
            .ToListAsync(cancellationToken);

        return candidates
            .Select(b => (Bin: (BinEntity?)b, Distance: GeoMath.DistanceMeters(place, new GeoPoint(b.Latitude, b.Longitude))))
            .Where(x => x.Distance <= _options.MergeRadiusMeters)
            .OrderBy(x => x.Distance)
            .FirstOrDefault();
    }

    /// <summary>
    /// Точка внутри прямоугольника Бишкека из настроек (не задан — пропускаем)
    /// </summary>
    private bool InsideCity(GeoPoint point)
    {
        if (_options.CitySouthWest.Length < 2 || _options.CityNorthEast.Length < 2)
            return true;
        return point.Longitude >= _options.CitySouthWest[0] && point.Longitude <= _options.CityNorthEast[0] &&
               point.Latitude >= _options.CitySouthWest[1] && point.Latitude <= _options.CityNorthEast[1];
    }

    /// <summary>
    /// Пройденная проверка
    /// </summary>
    private static ReportCheck Passed(string name, string detail) => new(name, CheckState.Passed, detail);

    /// <summary>
    /// Справочная строка, на решение не влияет
    /// </summary>
    private static ReportCheck Info(string name, string detail) => new(name, CheckState.Info, detail);

    /// <summary>
    /// Расстояние текстом: «350 м» или «1.2 км»
    /// </summary>
    private static string FormatDistance(double meters) =>
        meters >= 1000 ? $"{meters / 1000:0.#} км" : $"{meters:0} м";

    /// <summary>
    /// Сколько прошло времени текстом: минуты, часы или дни
    /// </summary>
    private static string FormatAge(TimeSpan age) =>
        age.TotalDays >= 1 ? $"{age.TotalDays:0} дн." : age.TotalHours >= 1 ? $"{age.TotalHours:0} ч" : $"{Math.Max(1, age.TotalMinutes):0} мин";

    /// <summary>
    /// Обрезать текст до 500 символов под колонку в БД
    /// </summary>
    private static string Truncate(string text) => text.Length > 500 ? text[..500] : text;

    /// <summary>
    /// Фото не прошло проверку: что проверяли, почему отказ (Message) и код ответа
    /// </summary>
    private sealed class Rejected(string check, string reason, string code = "422") : Exception(reason)
    {
        public string Check { get; } = check;
        public string Code { get; } = code;
    }
}
