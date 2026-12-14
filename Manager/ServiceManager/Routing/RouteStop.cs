using DomainModel.Models.Model.Geo;

namespace Manager.ServiceManager.Routing;

/// <summary>
/// Точка объезда для оптимизатора
/// </summary>
/// <param name="Id">Номер площадки</param>
/// <param name="Point">Где она</param>
/// <param name="Urgent">Срочно: бак переполнен или мусор рядом — сюда надо раньше</param>
public record RouteStop(Guid Id, GeoPoint Point, bool Urgent);
