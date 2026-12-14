using DomainModel.Models.Model.Auth;
using Models.DefaultModels;

namespace Service.Common.Auth;

/// <summary>
/// Вход и регистрация сотрудников Тазалыка
/// </summary>
public interface IAuthService
{
    /// <summary>
    /// Регистрация по коду сотрудника
    /// </summary>
    Task<ExecuteResult> Register(RegisterRequest request);

    /// <summary>
    /// Вход: в Message — JWT-токен
    /// </summary>
    Task<ExecuteResult> Login(LoginRequest request);

    /// <summary>
    /// Данные сотрудника по номеру из токена
    /// </summary>
    Task<DataExecuteResult<UserResponse>> GetUser(Guid userId);
}
