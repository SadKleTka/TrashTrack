namespace Manager.ServiceManager.Ai;

/// <summary>
/// Файл не удалось прочитать как изображение (не картинка или повреждён)
/// </summary>
public class InvalidImageException : Exception
{
    public InvalidImageException(string message, Exception? innerException = null)
        : base(message, innerException) {}
}
