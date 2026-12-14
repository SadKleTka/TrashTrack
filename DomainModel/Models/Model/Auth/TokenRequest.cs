namespace DomainModel.Models.Model.Auth;

/// <summary>
/// Данные для JWT-токена
/// </summary>
public class TokenRequest
{
    public string Id { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
}
