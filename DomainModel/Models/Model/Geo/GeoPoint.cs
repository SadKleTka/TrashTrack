namespace DomainModel.Models.Model.Geo;

/// <summary>
/// Точка на карте
/// </summary>
/// <param name="Latitude">Широта</param>
/// <param name="Longitude">Долгота</param>
public record GeoPoint(double Latitude, double Longitude)
{
    public override string ToString() =>
        string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{Latitude:F6}, {Longitude:F6}");
}
