using Enum.Enums;

namespace DomainModel.Models.Model.Auth;

/// <summary>
/// Сотрудник без секретных полей
/// </summary>
public record UserResponse(Guid Id, string Username, string Email, string FullName, UserRole Role);
