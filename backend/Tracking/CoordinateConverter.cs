using System;
using System.Collections.Generic;
using System.Linq;

public class GeoCoordinate
{
	public double Latitude { get; set; }
	public double Longitude { get; set; }
}

public class CartesianCoordinate
{
	public double X { get; set; }
	public double Y { get; set; }
}

public class CoordinateConverter2
{
	public CoordinateConverter2(Vec2<Geo> origin)
	{
		Origin = origin;
	}

	private const double EarthRadius = 6371e3; // Earth's radius in meters
	
	public Vec2<Geo> Origin { get; }

	public Vec2<Cartesian> ToCartesian(Vec2<Geo> geo)
	{
		var dLat = ToRadians(geo.Latitude() - Origin.Latitude());
		var dLon = ToRadians(geo.Longitude() - Origin.Longitude());

		// very rough approximation
		var x = Math.Sin(dLon) * EarthRadius * Math.Cos(ToRadians(Origin.Latitude()));
		var y = Math.Sin(dLat) * EarthRadius;
		
		return new (x, y);
	}
	
	public Vec2<Geo> ToGeo(Vec2<Cartesian> position)
	{
	    var dLat = position.Y / EarthRadius;
	    var dLon = position.X / (EarthRadius * Math.Cos(ToRadians(Origin.Latitude())));

	    var latitude = Origin.Latitude() + ToDegrees(dLat);
	    var longitude = Origin.Longitude() + ToDegrees(dLon);

	    return Geo.FromLatLong(latitude, longitude);
	}

	public static CoordinateConverter2 FromCoordinates(IReadOnlyCollection<Vec2<Geo>> geoCoordinates)
	{
		var origin = Geo.FromLatLong(
			geoCoordinates.Min(g => g.Latitude()),
			geoCoordinates.Min(g => g.Longitude())
		);

		return new(origin);
	}
	
	private static double ToRadians(double angle)
	{
		return Math.PI * angle / 180.0;
	}

	private static double ToDegrees(double angle)
	{
	    return angle * 180.0 / Math.PI;
	}
}