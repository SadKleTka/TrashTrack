using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Security.Authentication.Options;
using Security.Authentication.Services;

namespace Security.Authentication;

/// <summary>
/// Добавление аутентификации (JWT) и авторизации
/// </summary>
public static class AuthenticationInjection
{
    public static IServiceCollection AddAuthenticationModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var jwtOptions = configuration.GetSection(JwtOptions.Section).Get<JwtOptions>()
                         ?? throw new InvalidOperationException("Нет секции Jwt в appsettings");

        if (Encoding.UTF8.GetByteCount(jwtOptions.Key) < 32)
            throw new InvalidOperationException(
                "Jwt:Key не задан или короче 32 символов. Впишите его в TrashTrack.Mvc/appsettings.Local.json (шаблон — appsettings.Local.example.json)");

        services.AddSingleton(jwtOptions);

        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    ValidIssuer = jwtOptions.Issuer,
                    ValidAudience = jwtOptions.Audience,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.Key))
                };
            });

        services.AddAuthorization();
        services.AddSingleton<IJwtTokenGenerator, JwtTokenGenerator>();

        return services;
    }
}
