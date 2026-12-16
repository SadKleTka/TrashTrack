namespace DomainModel.Models.Model.Photo;

/// <summary>
/// Фото из хранилища: байты и тип картинки для ответа браузеру
/// </summary>
public record StoredPhoto(byte[] Data, string ContentType);
