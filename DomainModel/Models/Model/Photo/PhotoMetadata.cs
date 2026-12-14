using DomainModel.Models.Model.Geo;

namespace DomainModel.Models.Model.Photo;

/// <summary>
/// Что известно о фото из его EXIF
/// </summary>
public class PhotoMetadata
{
    /// <summary>
    /// Геометка, если телефон её записал
    /// </summary>
    public GeoPoint? Location { get; set; }

    /// <summary>
    /// Когда сделано фото (UTC), если известно
    /// </summary>
    public DateTime? TakenAt { get; set; }
}
