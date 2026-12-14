using DomainModel.Models.Model.Auth;

namespace Security.Authentication.Services;

/// <summary>
/// Создание JWT-токена
/// </summary>
public interface IJwtTokenGenerator
{
    string GenerateToken(TokenRequest tokenRequest);
}
