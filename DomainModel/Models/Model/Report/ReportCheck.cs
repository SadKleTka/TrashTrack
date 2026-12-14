using Enum.Enums;

namespace DomainModel.Models.Model.Report;

/// <summary>
/// Одна проверка присланного фото: что проверяли и чем кончилось
/// </summary>
/// <param name="Name">Что проверяли</param>
/// <param name="State">Итог</param>
/// <param name="Detail">Подробности для человека</param>
public record ReportCheck(string Name, CheckState State, string Detail);
