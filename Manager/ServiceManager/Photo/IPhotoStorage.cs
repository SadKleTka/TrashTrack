using DomainModel.Models.Model.Photo;

namespace Manager.ServiceManager.Photo;

/// <summary>
/// Хранилище присланных фото
/// </summary>
public interface IPhotoStorage
{
    /// <summary>
    /// Уменьшить фото, сохранить в БД и вернуть ссылку на него
    /// </summary>
    Task<string> SaveAsync(byte[] photo, CancellationToken cancellationToken = default);

    /// <summary>
    /// Достать фото по номеру (null — такого нет)
    /// </summary>
    Task<StoredPhoto?> GetAsync(Guid photoId, CancellationToken cancellationToken = default);
}
