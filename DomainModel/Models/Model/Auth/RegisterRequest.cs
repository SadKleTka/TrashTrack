using System.ComponentModel.DataAnnotations;
using Enum.Enums;

namespace DomainModel.Models.Model.Auth;

/// <summary>
/// Регистрация сотрудника Тазалыка
/// </summary>
/// <param name="Username">Логин</param>
/// <param name="Email">Почта</param>
/// <param name="FullName">Имя и фамилия</param>
/// <param name="Password">Пароль</param>
/// <param name="EmployeeCode">Код сотрудника, который выдаёт Тазалык: без него зарегистрироваться нельзя</param>
/// <param name="Role">Водитель или диспетчер</param>
public record RegisterRequest(
    string Username,
    [EmailAddress] string Email,
    string FullName,
    string Password,
    string EmployeeCode,
    UserRole Role = UserRole.Driver);
