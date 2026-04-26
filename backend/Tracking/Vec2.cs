public record Vec2(double X, double Y);


public record Vec2<T>(double X, double Y) : Vec2(X, Y) where T : CoordinateSystem
{
	public Vec2<T> Multiply(double s) => new(X * s, Y * s);
	public Vec2<T> Add(Vec2<T> o) => new(X + o.X, Y + o.Y);

	public static Vec2<T> Zero { get; } = new(0, 0);
}

public static class Vec2Extensions
{
	public static double Distance(this Vec2<Cartesian> a, Vec2<Cartesian> b)
	{
		var dx = a.X - b.X;
		var dy = a.Y - b.Y;
		return Math.Sqrt(dx * dx + dy * dy);
	}
	
	public static double Length(this Vec2<Cartesian> self) => self.Distance(Vec2<Cartesian>.Zero);
	
	public static double Latitude(this Vec2<Geo> self) => self.Y;
	public static double Longitude(this Vec2<Geo> self) => self.X;
}

public record CoordinateSystem;

public sealed record Cartesian : CoordinateSystem;

public sealed record Geo : CoordinateSystem
{
	public static Vec2<Geo> FromLatLong(double latitude, double longitude) => new(longitude, latitude);
}