using DomainModel.Models.Model.Photo;

namespace Manager.ServiceManager.Photo;

/// <summary>
/// Читает из фото геометку и время съёмки (EXIF)
/// </summary>
public interface IPhotoInspector
{
    /// <summary>
    /// Прочитать EXIF. Бросает InvalidImageException, если это не картинка
    /// </summary>
    PhotoMetadata Read(byte[] photo);
}
