using DomainModel.Models.Entity;
using Microsoft.EntityFrameworkCore;

namespace DataManager.DataContract;

/// <summary>
/// Класс для подключения к базе данных и создания Entity сущностей
/// </summary>
public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options) {}

    /// <summary>
    /// Сотрудники Тазалыка
    /// </summary>
    public DbSet<User> Users { get; set; }

    /// <summary>
    /// Контейнерные площадки
    /// </summary>
    public DbSet<Bin> Bins { get; set; }

    /// <summary>
    /// Присланные фото площадок
    /// </summary>
    public DbSet<BinReport> BinReports { get; set; }

    /// <summary>
    /// Сами фото (байты), на них ссылаются площадки и отчёты
    /// </summary>
    public DbSet<PhotoFile> Photos { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<User>().HasIndex(e => e.Username).IsUnique();
        modelBuilder.Entity<User>().HasIndex(e => e.Email).IsUnique();

        modelBuilder.Entity<Bin>().HasIndex(e => new { e.Latitude, e.Longitude });

        modelBuilder.Entity<BinReport>().HasIndex(e => e.PhotoHash);
        modelBuilder.Entity<BinReport>()
            .HasOne(r => r.Bin)
            .WithMany(b => b.Reports)
            .HasForeignKey(r => r.BinId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
