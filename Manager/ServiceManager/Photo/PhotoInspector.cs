using System.Globalization;
using DomainModel.Models.Model.Geo;
using DomainModel.Models.Model.Photo;
using Manager.ServiceManager.Ai;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Metadata.Profiles.Exif;

namespace Manager.ServiceManager.Photo;

/// <summary>
/// EXIF через ImageSharp. Ошибки библиотеки превращаем в InvalidImageException
/// </summary>
public class PhotoInspector : IPhotoInspector
{
    // В EXIF время съёмки записано по часам телефона без пояса. Если пояса нет — считаем, что снимали в Бишкеке (UTC+6)
    private static readonly TimeSpan DefaultOffset = TimeSpan.FromHours(6);

    public PhotoMetadata Read(byte[] photo)
    {
        ImageInfo info;
        try
        {
            info = Image.Identify(photo);
        }
        catch (UnknownImageFormatException ex)
        {
            throw new InvalidImageException("Файл не похож на изображение", ex);
        }
        catch (InvalidImageContentException ex)
        {
            throw new InvalidImageException("Изображение повреждено", ex);
        }

        var exif = info.Metadata.ExifProfile;
        if (exif == null)
            return new PhotoMetadata();

        return new PhotoMetadata
        {
            Location = ReadLocation(exif),
            TakenAt = ReadTakenAt(exif)
        };
    }

    private static GeoPoint? ReadLocation(ExifProfile exif)
    {
        var latitude = ReadCoordinate(exif, ExifTag.GPSLatitude, ExifTag.GPSLatitudeRef, "S");
        var longitude = ReadCoordinate(exif, ExifTag.GPSLongitude, ExifTag.GPSLongitudeRef, "W");
        if (latitude == null || longitude == null)
            return null;

        // 0,0 пишут некоторые телефоны, когда GPS не поймался
        if (Math.Abs(latitude.Value) < 0.0001 && Math.Abs(longitude.Value) < 0.0001)
            return null;

        return new GeoPoint(latitude.Value, longitude.Value);
    }

    /// <summary>
    /// Градусы, минуты, секунды → десятичные градусы
    /// </summary>
    private static double? ReadCoordinate(ExifProfile exif, ExifTag<Rational[]> valueTag, ExifTag<string> refTag, string negativeRef)
    {
        if (!exif.TryGetValue(valueTag, out var value) || value?.Value is not { Length: >= 1 } parts)
            return null;

        double result = 0;
        double divider = 1;
        foreach (var part in parts.Take(3))
        {
            if (part.Denominator == 0)
                return null;
            result += part.ToDouble() / divider;
            divider *= 60;
        }

        if (exif.TryGetValue(refTag, out var reference) &&
            string.Equals(reference?.Value?.Trim(), negativeRef, StringComparison.OrdinalIgnoreCase))
            result = -result;

        return result;
    }

    private static DateTime? ReadTakenAt(ExifProfile exif)
    {
        string? raw = null;
        if (exif.TryGetValue(ExifTag.DateTimeOriginal, out var original))
            raw = original?.Value;
        if (string.IsNullOrWhiteSpace(raw) && exif.TryGetValue(ExifTag.DateTime, out var changed))
            raw = changed?.Value;

        if (string.IsNullOrWhiteSpace(raw) ||
            !DateTime.TryParseExact(raw.Trim().TrimEnd('\0'), "yyyy:MM:dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var local))
            return null;

        var offset = DefaultOffset;
        if (exif.TryGetValue(ExifTag.OffsetTimeOriginal, out var offsetValue) &&
            TimeSpan.TryParse(offsetValue?.Value?.TrimStart('+'), CultureInfo.InvariantCulture, out var parsed))
            offset = offsetValue!.Value!.StartsWith('-') ? -parsed.Duration() : parsed;

        return new DateTimeOffset(local, offset).UtcDateTime;
    }
}
