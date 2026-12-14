namespace DomainModel.Models.Model.Auth;

/// <summary>
/// Вход: логин или почта и пароль
/// </summary>
public record LoginRequest(string Login, string Password);
