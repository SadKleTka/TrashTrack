using DomainModel.Models.Model.Report;
using Models.DefaultModels;

namespace Service.Common.Report;

/// <summary>
/// Приём фото площадок от жителей и камер
/// </summary>
public interface IReportService
{
    /// <summary>
    /// Проверить фото (повтор, место, время, ИИ) и, если всё хорошо, отметить площадку на карте
    /// </summary>
    Task<DataExecuteResult<ReportResult>> Submit(ReportSubmission submission, CancellationToken cancellationToken = default);
}
