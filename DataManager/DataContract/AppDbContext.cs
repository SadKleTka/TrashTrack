using Microsoft.EntityFrameworkCore;

namespace DataManager.DataContract;

/// <summary>
/// Класс для подключения к базе данных и создания Entity сущностей
/// </summary>
public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options) {}

    // Сюда добавляются DbSet<...> сущностей из DomainModel/Models/Entity

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
    }
}
