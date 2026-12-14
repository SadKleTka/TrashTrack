using System.Globalization;
using System.Text;
using System.Text.Json.Serialization;
using DataManager.DataContract;
using Manager.ServiceManager.Photo;
using Microsoft.EntityFrameworkCore;
using Service.Common.ServiceInjector;
using TrashTrack.Mvc.MiddleWare;

Console.OutputEncoding = Encoding.UTF8;
Console.InputEncoding = Encoding.UTF8;

// Числа в формах и ответах — с точкой (браузер шлёт latitude=42.87), а не с запятой, как в русской культуре Windows
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.InvariantCulture;

var builder = WebApplication.CreateBuilder(args);

// Секреты (строка подключения, ключ 2ГИС, ключ JWT, код сотрудника) — в appsettings.Local.json, он не коммитится.
// Шаблон: appsettings.Local.example.json
builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: true);
// Enum в запросах строками ("Driver"), как и в ответах
builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddControllersWithViews();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddTheSystem(builder.Configuration);

// Присланные фото лежат в wwwroot/uploads и отдаются как статика
builder.Services.Configure<PhotoStorageOptions>(o =>
{
    o.RootPath = Path.Combine(builder.Environment.WebRootPath, "uploads");
    o.UrlPrefix = "/uploads";
});

var app = builder.Build();

// Схема БД догоняет миграции при старте. Если БД недоступна, сайт всё равно стартует (ИИ-анализ работает и без неё)
using (var scope = app.Services.CreateScope())
{
    try
    {
        scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.Migrate();
    }
    catch (Exception ex)
    {
        app.Logger.LogError(ex, "Не удалось применить миграции БД: {Message}", ex.Message);
    }
}

app.UseMiddleware<ExceptionHandler>();

app.UseStaticFiles();

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.MapControllerRoute(
    name: "areas",
    pattern: "{area:exists}/{controller=Home}/{action=Index}/{id?}");

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.MapGet("/", () => Results.Redirect("/MainMenu/Home/Index"));

app.MapControllers();
app.Run();
