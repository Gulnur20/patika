using NetTopologySuite;
using NetTopologySuite.Geometries;

namespace Patika.Application.Common;

/// <summary>Koordinat oluşturmanın tek yeri. X = boylam, Y = enlem, Z = irtifa.</summary>
public static class Geography
{
    /// <summary>4326 = GPS'in kullandığı koordinat sistemi (WGS 84).</summary>
    public const int Srid = 4326;

    public static readonly GeometryFactory Factory = NtsGeometryServices.Instance.CreateGeometryFactory(Srid);

    /// <summary>Enlem-boylam sırasıyla alır, karışıklığı burada bir kez çözüyoruz.</summary>
    public static Point Point(double latitude, double longitude) =>
        Factory.CreatePoint(new Coordinate(longitude, latitude));
}
