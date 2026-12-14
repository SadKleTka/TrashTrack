namespace Manager.ServiceManager.TwoGis;

/// <summary>
/// 2ГИС не ответил или ответил не так, как ждали. Сообщение можно показывать человеку
/// </summary>
public class TwoGisException : Exception
{
    public TwoGisException(string message, Exception? innerException = null)
        : base(message, innerException) {}
}
