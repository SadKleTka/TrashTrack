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
using BinEntity = DomainModel.Models.Entity.Bin;
using BinReportEntity = DomainModel.Models.Entity.BinReport;

namespace Service.Common.Report;

/// <summary>
/// Приём фото площадок. Проверки по порядку, на первой проваленной фото отклоняется:
/// 1) это фото ещё не присылали; 2) место: геолокация телефона или ссылка 2ГИС + геометка фото рядом с ней;
/// 3) фото свежее; 4) точка в черте города; 5) ИИ видит контейнер для мусоровоза (не урну).
/// Справочно: отмечены ли в 2ГИС мусорные контейнеры рядом.
/// </summary>
public class ReportService : IReportService
{
    private readonly AppDbContext _context;
    private readonly IAnalysisService _analysisService;
    private readonly IPhotoInspector _photoInspector;
    private readonly IPhotoStorage _photoStorage;
    private readonly ITwoGisLinkResolver _linkResolver;
    private readonly ITwoGisCatalog _catalog;
    private readonly ReportOptions _options;

    public ReportService(AppDbContext context, IAnalysisService analysisService, IPhotoInspector photoInspector,
        IPhotoStorage photoStorage, ITwoGisLinkResolver linkResolver, ITwoGisCatalog catalog, IOptions<ReportOptions> options)
    {
        _context = context;
        _analysisService = analysisService;
        _photoInspector = photoInspector;
        _photoStorage = photoStorage;
        _linkResolver = linkResolver;
        _catalog = catalog;
        _options = options.Value;
    }

    public async Task<DataExecuteResult<ReportResult>> Submit(ReportSubmission submission, CancellationToken cancellationToken = default)
    {
        var result = new ReportResult();
        var checks = result.Checks;

        DataExecuteResult<ReportResult> Reject(string name, string detail, string code = "422")
        {
            checks.Add(new ReportCheck(name, CheckState.Failed, detail));
            return new DataExecuteResult<ReportResult>(detail, ExecuteState.Error, code, result);
        }

        // 1. Одно и то же фото дважды не принимаем
        var hash = Convert.ToHexString(SHA256.HashData(submission.Photo)).ToLowerInvariant();
        if (await _context.BinReports.AnyAsync(r => r.PhotoHash == hash, cancellationToken))
            return Reject("Повтор", "Это фото уже присылали", "409");
        checks.Add(new ReportCheck("Повтор", CheckState.Passed, "Фото прислали впервые"));

        PhotoMetadata metadata;
        try
        {
            metadata = _photoInspector.Read(submission.Photo);
        }
        catch (InvalidImageException ex)
        {
            return Reject("Фото", ex.Message, "415");
        }

        // 2–3. Место и время съёмки
        GeoPoint place;
        double? distance = null;
        if (submission.Source == ReportSource.Upload)
        {
            try
            {
                place = await _linkResolver.ResolveAsync(submission.TwoGisLink ?? string.Empty, cancellationToken);
            }
            catch (TwoGisException ex)
            {
                return Reject("Ссылка 2ГИС", ex.Message, "400");
            }
            checks.Add(new ReportCheck("Ссылка 2ГИС", CheckState.Passed, $"Точка {place}"));

            if (metadata.Location == null)
            {
                if (_options.RequirePhotoLocation)
                    return Reject("Геометка фото",
                        "В фото нет геометки, поэтому нельзя проверить, что оно сделано в этом месте. " +
                        "Включите геолокацию в настройках камеры телефона и отправьте оригинал фото (мессенджеры стирают геометку) " +
                        "или сфотографируйте бак через вкладку «Камера».");
                checks.Add(new ReportCheck("Геометка фото", CheckState.Info, "Геометки нет, место не проверено"));
            }
            else
            {
                distance = GeoMath.DistanceMeters(metadata.Location, place);
                if (distance > _options.MaxPhotoDistanceMeters)
                    return Reject("Геометка фото",
                        $"Фото сделано в {FormatDistance(distance.Value)} от точки из ссылки (можно не дальше {_options.MaxPhotoDistanceMeters:0} м). " +
                        "Укажите в 2ГИС то место, где стоят баки на фото.");
                checks.Add(new ReportCheck("Геометка фото", CheckState.Passed, $"Фото сделано в {FormatDistance(distance.Value)} от точки из ссылки"));
            }

            if (metadata.TakenAt is { } takenAt)
            {
                var age = DateTime.UtcNow - takenAt;
                if (age.TotalHours > _options.MaxPhotoAgeHours)
                    return Reject("Время съёмки",
                        $"Фото сделано {FormatAge(age)} назад, а нужно не старше {_options.MaxPhotoAgeHours:0} ч: заполненность бака меняется каждый день");
                checks.Add(new ReportCheck("Время съёмки", CheckState.Passed, age.TotalMinutes < 0 ? "Только что" : $"{FormatAge(age)} назад"));
            }
            else
            {
                checks.Add(new ReportCheck("Время съёмки", CheckState.Info, "В фото нет даты съёмки"));
            }
        }
        else
        {
            if (submission.Latitude is not { } latitude || submission.Longitude is not { } longitude)
                return Reject("Геолокация", "Нет геолокации: разрешите сайту доступ к местоположению", "400");

            place = new GeoPoint(latitude, longitude);
            if (submission.Source == ReportSource.Camera && submission.Accuracy > _options.MaxGpsAccuracyMeters)
                return Reject("Геолокация",
                    $"Геолокация неточная (±{submission.Accuracy:0} м, нужно не хуже ±{_options.MaxGpsAccuracyMeters:0} м). Выйдите на открытое место и попробуйте ещё раз");

            var detail = submission.Source == ReportSource.CityCamera
                ? $"Камера стоит в точке {place}"
                : $"Телефон в точке {place}" + (submission.Accuracy is { } accuracy ? $", точность ±{accuracy:0} м" : "");
            checks.Add(new ReportCheck("Геолокация", CheckState.Passed, detail));
            checks.Add(new ReportCheck("Время съёмки", CheckState.Passed, "Снято камерой прямо сейчас"));
        }

        // 4. Тазалык работает только в Бишкеке
        if (!InsideCity(place))
            return Reject("Город", "Точка за пределами Бишкека");

        // Справочно: знает ли 2ГИС о контейнерах в этом месте (на решение не влияет — в 2ГИС отмечены не все)
        try
        {
            var container = await _catalog.FindNearestContainerAsync(place, _options.TwoGisContainerRadiusMeters, cancellationToken);
            checks.Add(new ReportCheck("Контейнеры в 2ГИС", CheckState.Info, container is { } c
                ? $"Рядом отмечено «{c.Name}», {FormatDistance(c.DistanceMeters)}"
                : $"В радиусе {_options.TwoGisContainerRadiusMeters:0} м контейнеры в 2ГИС не отмечены"));
        }
        catch (TwoGisException ex)
        {
            checks.Add(new ReportCheck("Контейнеры в 2ГИС", CheckState.Info, ex.Message));
        }

        // 5. ИИ: на фото должен быть контейнер, который вывозит мусоровоз, или куча мусора
        AnalysisExecuteResult analysis;
        using (var stream = new MemoryStream(submission.Photo, writable: false))
            analysis = await _analysisService.AnalyzePhoto(stream, cancellationToken);

        if (!analysis.IsOK || analysis.Result == null)
            return Reject("ИИ", analysis.Message, analysis.MessageCode == "415" ? "415" : "503");

        var ai = analysis.Result;
        result.Analysis = ai;
        if (!ai.NeedsTruck)
            return Reject("ИИ", ai.UrnCount > 0
                ? "На фото урна — её выносят вручную до ближайшего контейнера, мусоровоз к ней не едет"
                : "ИИ не нашёл на фото мусорный контейнер или кучу мусора. Сфотографируйте контейнерную площадку целиком");
        checks.Add(new ReportCheck("ИИ", CheckState.Passed, ai.Summary));

        // Всё проверено: сохраняем фото и отмечаем площадку
        var photoUrl = await _photoStorage.SaveAsync(submission.Photo, submission.Extension, cancellationToken);
        var now = DateTime.UtcNow;

        var (bin, binDistance) = await FindNearestBin(place, cancellationToken);
        if (bin == null)
        {
            bin = new BinEntity { Latitude = place.Latitude, Longitude = place.Longitude, CreatedAt = now };
            _context.Bins.Add(bin);
            result.IsNewBin = true;
            checks.Add(new ReportCheck("Площадка", CheckState.Info, "Новая площадка — появилась на карте мусоровоза"));
        }
        else
        {
            checks.Add(new ReportCheck("Площадка", CheckState.Info, $"Площадка уже на карте ({FormatDistance(binDistance)} отсюда), фото добавлено к ней"));
        }

        Apply(bin, ai, photoUrl, now);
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
        result.Bin = BinService.ToView(bin);

        var message = result.Bin.NeedsPickup
            ? "Спасибо! Площадка отмечена на карте мусоровоза"
            : "Спасибо! Бак пока не полный — мусоровоз не нужен, но площадка обновлена на карте";
        return new DataExecuteResult<ReportResult>(message, ExecuteState.OK, "200", result);
    }

    private static void Apply(BinEntity bin, AnalysisResult ai, string photoUrl, DateTime now)
    {
        bin.Status = ai.Status;
        bin.FillLevel = ai.FillLevel;
        bin.HasGarbageNearby = ai.HasGarbageNearby;
        bin.Summary = Truncate(ai.Summary);
        bin.LastPhotoUrl = photoUrl;
        bin.LastReportAt = now;
        bin.ReportsCount++;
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

    private bool InsideCity(GeoPoint point)
    {
        if (_options.CitySouthWest.Length < 2 || _options.CityNorthEast.Length < 2)
            return true;
        return point.Longitude >= _options.CitySouthWest[0] && point.Longitude <= _options.CityNorthEast[0] &&
               point.Latitude >= _options.CitySouthWest[1] && point.Latitude <= _options.CityNorthEast[1];
    }

    private static string FormatDistance(double meters) =>
        meters >= 1000 ? $"{meters / 1000:0.#} км" : $"{meters:0} м";

    private static string FormatAge(TimeSpan age) =>
        age.TotalDays >= 1 ? $"{age.TotalDays:0} дн." : age.TotalHours >= 1 ? $"{age.TotalHours:0} ч" : $"{Math.Max(1, age.TotalMinutes):0} мин";

    private static string Truncate(string text) => text.Length > 500 ? text[..500] : text;
}
