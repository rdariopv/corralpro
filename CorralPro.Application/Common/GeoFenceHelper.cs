namespace CorralPro.Application.Common;

public static class GeoFenceHelper
{
    private const double EarthRadiusMeters = 6_371_000.0;

    public static double? DistanceMeters(decimal? lat1, decimal? lng1, decimal? lat2, decimal? lng2)
    {
        if (!lat1.HasValue || !lng1.HasValue || !lat2.HasValue || !lng2.HasValue)
            return null;

        var dLat = ToRadians((double)(lat2.Value - lat1.Value));
        var dLng = ToRadians((double)(lng2.Value - lng1.Value));
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                Math.Cos(ToRadians((double)lat1.Value)) *
                Math.Cos(ToRadians((double)lat2.Value)) *
                Math.Sin(dLng / 2) * Math.Sin(dLng / 2);
        var c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
        return EarthRadiusMeters * c;
    }

    public static bool IsOutsideFarm(
        decimal? corralLat,
        decimal? corralLng,
        int allowedRadiusMeters,
        decimal? pointLat,
        decimal? pointLng)
    {
        if (allowedRadiusMeters <= 0) return false;
        var distance = DistanceMeters(corralLat, corralLng, pointLat, pointLng);
        return distance.HasValue && distance.Value > allowedRadiusMeters;
    }

    private static double ToRadians(double deg) => deg * Math.PI / 180.0;
}
