namespace Manager.ServiceManager.Photo;

/// <summary>
/// Хранилище присланных фото
/// </summary>
public interface IPhotoStorage
{
    /// <summary>
    /// Сохранить фото и вернуть ссылку на него
    /// </summary>
    Task<string> SaveAsync(byte[] photo, string extension, CancellationToken cancellationToken = default);
}
