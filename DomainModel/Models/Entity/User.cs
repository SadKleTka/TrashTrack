using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Enum.Enums;

namespace DomainModel.Models.Entity;

/// <summary>
/// Сотрудник Тазалыка (водитель мусоровоза, диспетчер)
/// </summary>
[Table("User")]
public class User
{
    /// <summary>
    /// Номер пользователя
    /// </summary>
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public Guid UserId { get; set; }

    /// <summary>
    /// Логин
    /// </summary>
    [Required]
    [MaxLength(64)]
    public string Username { get; set; } = string.Empty;

    /// <summary>
    /// Электронная почта
    /// </summary>
    [Required]
    [MaxLength(256)]
    public string Email { get; set; } = string.Empty;

    /// <summary>
    /// Хэш пароля (BCrypt)
    /// </summary>
    [Required]
    public string Password { get; set; } = string.Empty;

    /// <summary>
    /// Имя и фамилия
    /// </summary>
    [MaxLength(128)]
    public string FullName { get; set; } = string.Empty;

    /// <summary>
    /// Роль
    /// </summary>
    public UserRole Role { get; set; }

    /// <summary>
    /// Дата регистрации (UTC)
    /// </summary>
    public DateTime CreatedAt { get; set; }

    public override string ToString() => Username;
}
