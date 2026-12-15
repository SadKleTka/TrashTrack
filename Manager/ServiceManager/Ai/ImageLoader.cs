using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace Manager.ServiceManager.Ai;

/// <summary>
/// Чтение картинок через ImageSharp. Ошибки библиотеки превращаем в InvalidImageException,
/// чтобы сервисы не зависели от ImageSharp
/// </summary>
internal static class ImageLoader
{
    /// <summary>
    /// Открыть картинку из потока; не картинка — InvalidImageException
    /// </summary>
    public static async Task<Image<Rgb24>> LoadAsync(Stream image, CancellationToken cancellationToken)
    {
        try { return await Image.LoadAsync<Rgb24>(image, cancellationToken); }
        catch (ImageFormatException ex) { throw ToOurError(ex); }
    }

    /// <summary>
    /// Прочитать размеры и метаданные картинки, не раскодируя пиксели
    /// </summary>
    public static ImageInfo Identify(byte[] image)
    {
        try { return Image.Identify(image); }
        catch (ImageFormatException ex) { throw ToOurError(ex); }
    }

    /// <summary>
    /// Ошибка ImageSharp → наша InvalidImageException с понятным текстом
    /// </summary>
    private static InvalidImageException ToOurError(ImageFormatException ex) =>
        new(ex is UnknownImageFormatException ? "Файл не похож на изображение" : "Изображение повреждено", ex);
}
