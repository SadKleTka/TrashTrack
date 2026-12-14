namespace Service.Common.Auth;

/// <summary>
/// Настройки регистрации из секции "Auth"
/// </summary>
public class AuthOptions
{
    public const string Section = "Auth";

    /// <summary>
    /// Код сотрудника: его выдаёт Тазалык своим водителям и диспетчерам, без него зарегистрироваться нельзя.
    /// Секрет — лежит в appsettings.Local.json
    /// </summary>
    public string EmployeeCode { get; set; } = string.Empty;
}
