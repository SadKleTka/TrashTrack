namespace Manager.ServiceManager.Photo;

/// <summary>
/// Куда сохранять присланные фото
/// </summary>
public class PhotoStorageOptions
{
    /// <summary>
    /// Папка на диске (обычно wwwroot/uploads, задаётся в Program.cs)
    /// </summary>
    public string RootPath { get; set; } = "uploads";

    /// <summary>
    /// С какого адреса сайт отдаёт эту папку
    /// </summary>
    public string UrlPrefix { get; set; } = "/uploads";
}
