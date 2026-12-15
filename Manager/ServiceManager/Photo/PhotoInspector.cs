using System.Globalization;
using DomainModel.Models.Model.Geo;
using DomainModel.Models.Model.Photo;
using Manager.ServiceManager.Ai;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Metadata.Profiles.Exif;

namespace Manager.ServiceManager.Photo;

/// <summary>
/// Читает из EXIF фото геометку и время съёмки
/// </summary>
public class PhotoInspector : IPhotoInspector
{
    // Часовой пояс, если телефон его не записал: снимали в Бишкеке (UTC+6)
    private static readonly TimeSpan Bishkek = TimeSpan.FromHours(6);

    /// <summary>
    /// Прочитать из EXIF геометку и время съёмки (нет EXIF — пустые данные)
    /// </summary>
    public PhotoMetadata Read(byte[] photo)
    {
        var exif = ImageLoader.Identify(photo).Metadata.ExifProfile;
        if (exif == null)
            return new PhotoMetadata();

        return new PhotoMetadata { Location = ReadLocation(exif), TakenAt = ReadTakenAt(exif) };
    }

    /// <summary>
    /// Геометка из EXIF (null — её нет или телефон записал 0,0)
    /// </summary>
    private static GeoPoint? ReadLocation(ExifProfile exif)
    {
        var latitude = ToDegrees(Get(exif, ExifTag.GPSLatitude), Get(exif, ExifTag.GPSLatitudeRef), "S");
        var longitude = ToDegrees(Get(exif, ExifTag.GPSLongitude), Get(exif, ExifTag.GPSLongitudeRef), "W");
        if (latitude == null || longitude == null)
            return null;

        // 0,0 пишут некоторые телефоны, когда GPS не поймался
        if (Math.Abs(latitude.Value) < 0.0001 && Math.Abs(longitude.Value) < 0.0001)
            return null;

        return new GeoPoint(latitude.Value, longitude.Value);
    }

    /// <summary>
    /// [градусы, минуты, секунды] → десятичные градусы; южная широта и западная долгота — с минусом
    /// </summary>
    private static double? ToDegrees(Rational[]? parts, string? reference, string negativeReference)
    {
        if (parts is not { Length: > 0 } || parts.Any(p => p.Denominator == 0))
            return null;

        var degrees = parts.Take(3).Select((part, i) => part.ToDouble() / Math.Pow(60, i)).Sum();
        return reference?.Trim().Equals(negativeReference, StringComparison.OrdinalIgnoreCase) == true ? -degrees : degrees;
    }

    /// <summary>
    /// Значение тега EXIF или default, если тега нет
    /// </summary>
    private static T? Get<T>(ExifProfile exif, ExifTag<T> tag) =>
        exif.TryGetValue(tag, out var value) ? value!.Value : default;

    /// <summary>
    /// Время съёмки в UTC; без часового пояса считаем, что снимали в Бишкеке
    /// </summary>
    private static DateTime? ReadTakenAt(ExifProfile exif)
    {
        // Время съёмки, а если его нет — время последнего изменения. Формат EXIF: "2026:12:15 14:30:00"
        var raw = Get(exif, ExifTag.DateTimeOriginal);
        if (string.IsNullOrWhiteSpace(raw))
            raw = Get(exif, ExifTag.DateTime);

        if (!DateTime.TryParseExact(raw?.Trim().TrimEnd('\0'), "yyyy:MM:dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var local))
            return null;

        // Часовой пояс телефон пишет отдельно: "+06:00"
        var offsetText = Get(exif, ExifTag.OffsetTimeOriginal);
        var offset = TimeSpan.TryParse(offsetText?.TrimStart('+'), CultureInfo.InvariantCulture, out var parsed)
            ? (offsetText!.StartsWith('-') ? -parsed.Duration() : parsed)
            : Bishkek;

        return new DateTimeOffset(local, offset).UtcDateTime;
    }
}
