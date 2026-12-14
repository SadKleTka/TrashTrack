using DomainModel.Models.Model.Analysis;
using DomainModel.Models.Model.Bins;

namespace DomainModel.Models.Model.Report;

/// <summary>
/// Что стало с присланным фото
/// </summary>
public class ReportResult
{
    /// <summary>
    /// Фото принято и попало на карту
    /// </summary>
    public bool Accepted { get; set; }

    /// <summary>
    /// Площадка новая (раньше в этом месте баков не отмечали)
    /// </summary>
    public bool IsNewBin { get; set; }

    /// <summary>
    /// Все проверки по порядку
    /// </summary>
    public List<ReportCheck> Checks { get; set; } = [];

    /// <summary>
    /// Что увидел ИИ (если до него дошло)
    /// </summary>
    public AnalysisResult? Analysis { get; set; }

    /// <summary>
    /// Площадка на карте (если фото принято)
    /// </summary>
    public BinView? Bin { get; set; }
}
