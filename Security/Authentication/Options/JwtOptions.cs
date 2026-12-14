namespace Security.Authentication.Options;

/// <summary>
/// Настройки JWT из секции "Jwt". Key — секрет, лежит в appsettings.Local.json
/// </summary>
public class JwtOptions
{
    public const string Section = "Jwt";

    /// <summary>
    /// Ключ подписи, не короче 32 символов
    /// </summary>
    public string Key { get; set; } = string.Empty;

    public string Issuer { get; set; } = string.Empty;

    public string Audience { get; set; } = string.Empty;

    /// <summary>
    /// Сколько живёт токен: смена водителя ~12 часов
    /// </summary>
    public int ExpirationMinutes { get; set; } = 720;
}
