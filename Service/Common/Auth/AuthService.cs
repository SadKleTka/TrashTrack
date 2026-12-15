using System.Security.Cryptography;
using System.Text;
using DataManager.DataContract;
using DomainModel.Models.Entity;
using DomainModel.Models.Model.Auth;
using Enum.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Models.DefaultModels;
using Security.Authentication.Services;
using BCryptNet = BCrypt.Net.BCrypt;

namespace Service.Common.Auth;

/// <summary>
/// Вход и регистрация сотрудников Тазалыка
/// </summary>
public class AuthService : IAuthService
{
    private readonly AppDbContext _context;
    private readonly IJwtTokenGenerator _jwtTokenGenerator;
    private readonly AuthOptions _options;

    public AuthService(AppDbContext context, IJwtTokenGenerator jwtTokenGenerator, IOptions<AuthOptions> options)
    {
        _context = context;
        _jwtTokenGenerator = jwtTokenGenerator;
        _options = options.Value;
    }

    /// <summary>
    /// Проверить логин или почту и пароль, выдать JWT-токен
    /// </summary>
    public async Task<ExecuteResult> Login(LoginRequest request)
    {
        var login = (request.Login ?? string.Empty).Trim().ToLowerInvariant();
        var user = await _context.Users.AsNoTracking()
            .FirstOrDefaultAsync(e => e.Email == login || e.Username == login);

        if (user is null || !BCryptNet.Verify(request.Password ?? string.Empty, user.Password))
            return new ExecuteResult("Неправильный логин или пароль", ExecuteState.Error, "401");

        var token = _jwtTokenGenerator.GenerateToken(new TokenRequest
        {
            Id = user.UserId.ToString(),
            Username = user.Username,
            Email = user.Email,
            Role = user.Role.ToString()
        });

        return new ExecuteResult(token, ExecuteState.OK, "200");
    }

    /// <summary>
    /// Создать сотрудника по коду Тазалыка: водителя или диспетчера
    /// </summary>
    public async Task<ExecuteResult> Register(RegisterRequest r)
    {
        if (string.IsNullOrWhiteSpace(_options.EmployeeCode))
            return new ExecuteResult("Регистрация закрыта: не задан Auth:EmployeeCode в настройках сервера", ExecuteState.Error, "503");

        if (!SameCode(r.EmployeeCode ?? string.Empty, _options.EmployeeCode))
            return new ExecuteResult("Неверный код сотрудника. Его выдаёт диспетчерская Тазалыка", ExecuteState.Error, "403");

        var username = (r.Username ?? string.Empty).Trim().ToLowerInvariant();
        var email = (r.Email ?? string.Empty).Trim().ToLowerInvariant();
        if (username.Length < 3 || !email.Contains('@'))
            return new ExecuteResult("Логин — от 3 символов, почта — с @", ExecuteState.Error, "400");

        if (await _context.Users.AnyAsync(e => e.Email == email || e.Username == username))
            return new ExecuteResult("Почта или логин уже зарегистрированы", ExecuteState.Error, "409");

        var check = IsStrongPassword(r.Password ?? string.Empty);
        if (!check.IsOK)
            return check;

        // Админа через сайт не создать: только водитель или диспетчер
        var role = r.Role == UserRole.Dispatcher ? UserRole.Dispatcher : UserRole.Driver;

        _context.Users.Add(new User
        {
            Username = username,
            Email = email,
            FullName = (r.FullName ?? string.Empty).Trim(),
            Password = BCryptNet.HashPassword(r.Password),
            Role = role,
            CreatedAt = DateTime.UtcNow
        });
        await _context.SaveChangesAsync();

        return new ExecuteResult("Регистрация прошла успешно, можете войти", ExecuteState.OK, "200");
    }

    /// <summary>
    /// Данные сотрудника по его номеру
    /// </summary>
    public async Task<DataExecuteResult<UserResponse>> GetUser(Guid userId)
    {
        var user = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserId == userId);
        if (user == null)
            return new DataExecuteResult<UserResponse>("Сотрудник не найден", ExecuteState.Error, "404");

        return new DataExecuteResult<UserResponse>("OK", ExecuteState.OK, "200",
            new UserResponse(user.UserId, user.Username, user.Email, user.FullName, user.Role));
    }

    /// <summary>
    /// Сравнение кода за одинаковое время, чтобы его нельзя было подобрать по задержке ответа
    /// </summary>
    private static bool SameCode(string given, string expected)
    {
        return CryptographicOperations.FixedTimeEquals(
            SHA256.HashData(Encoding.UTF8.GetBytes(given.Trim())),
            SHA256.HashData(Encoding.UTF8.GetBytes(expected.Trim())));
    }

    /// <summary>
    /// Проверить пароль: от 8 символов, заглавная и строчная буква, цифра
    /// </summary>
    private static ExecuteResult IsStrongPassword(string password)
    {
        var rules = new Dictionary<string, bool>
        {
            { "Пароль не может быть меньше 8 символов.", password.Length >= 8 },
            { "В пароле должна быть хотя бы одна заглавная буква.", password.Any(char.IsUpper) },
            { "В пароле должна быть хотя бы одна маленькая буква.", password.Any(char.IsLower) },
            { "В пароле должна быть хотя бы одна цифра.", password.Any(char.IsDigit) }
        };

        var errors = rules.Where(r => !r.Value).Select(r => r.Key).ToList();
        return errors.Count == 0
            ? new ExecuteResult { State = ExecuteState.OK }
            : new ExecuteResult(string.Join(Environment.NewLine, errors), ExecuteState.Error, "400");
    }
}
