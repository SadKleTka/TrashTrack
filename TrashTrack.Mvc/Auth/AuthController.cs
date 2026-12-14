using System.Security.Claims;
using DomainModel.Models.Model.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Service.Common.Auth;

namespace TrashTrack.Mvc.Auth;

/// <summary>
/// Вход и регистрация сотрудников Тазалыка
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class AuthController : TrashTrackController
{
    private readonly IAuthService _service;

    public AuthController(ILoggerFactory loggerFactory, IAuthService service) : base(loggerFactory)
    {
        _service = service;
    }

    /// <summary>
    /// Регистрация сотрудника по коду, который выдаёт Тазалык
    /// </summary>
    /// <param name="request">Логин, почта, имя, пароль, код сотрудника, роль</param>
    [HttpPost]
    [Route("register")]
    public async Task<ActionResult> Register([FromBody] RegisterRequest request)
    {
        var result = await _service.Register(request);
        _logger.Log(result.Message, result.State);
        return JsonContent(new { state = result.IsOK, message = result.Message, serviceResponse = result.MessageCode });
    }

    /// <summary>
    /// Вход: в message — JWT-токен
    /// </summary>
    /// <param name="request">Логин или почта и пароль</param>
    [HttpPost]
    [Route("login")]
    public async Task<ActionResult> Login([FromBody] LoginRequest request)
    {
        var result = await _service.Login(request);
        _logger.Log(result.IsOK ? $"Вход: {request.Login}" : result.Message, result.State);
        return JsonContent(new { state = result.IsOK, message = result.Message, serviceResponse = result.MessageCode });
    }

    /// <summary>
    /// Кто вошёл
    /// </summary>
    [HttpGet]
    [Route("me")]
    [Authorize]
    public async Task<ActionResult> Me()
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            return Unauthorized();

        var result = await _service.GetUser(userId);
        if (!result.IsOK)
            return Unauthorized();

        return JsonContent(new { state = true, message = result.Message, user = result.Data });
    }
}
