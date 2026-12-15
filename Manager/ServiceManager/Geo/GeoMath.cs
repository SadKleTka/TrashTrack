using DomainModel.Models.Model.Geo;

namespace Manager.ServiceManager.Geo;

/// <summary>
/// Расстояния на поверхности Земли
/// </summary>
public static class GeoMath
{
    private const double EarthRadiusMeters = 6_371_000;

    /// <summary>
    /// Расстояние между точками по дуге (формула гаверсинусов), м
    /// </summary>
    public static double DistanceMeters(GeoPoint a, GeoPoint b)
    {
        var dLat = ToRadians(b.Latitude - a.Latitude);
        var dLon = ToRadians(b.Longitude - a.Longitude);
        var h = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                Math.Cos(ToRadians(a.Latitude)) * Math.Cos(ToRadians(b.Latitude)) *
                Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        return 2 * EarthRadiusMeters * Math.Asin(Math.Min(1, Math.Sqrt(h)));
    }

    /// <summary>
    /// Сколько градусов широты и долготы в radiusMeters около точки: для грубого отбора в БД перед точным расстоянием
    /// </summary>
    public static (double Lat, double Lon) DegreesAround(GeoPoint point, double radiusMeters)
    {
        var lat = radiusMeters / 111_320d;
        var lon = radiusMeters / (111_320d * Math.Max(0.01, Math.Cos(ToRadians(point.Latitude))));
        return (lat, lon);
    }

    /// <summary>
    /// Градусы → радианы
    /// </summary>
    private static double ToRadians(double degrees) => degrees * Math.PI / 180;
}
