using NUnit.Framework;
using System.Collections.Generic;

[TestFixture]
public class CoordinateConverterTests
{
	[Test]
	public void RoundTrip()
	{
		// Arrange
		var origin = Geo.FromLatLong(49.8914, 10.8869);
		var converter = new CoordinateConverter2(origin);
		var geo = origin.Multiply(1.000000001);

		var cartesian = converter.ToCartesian(geo);
		AssertPosition(cartesian, Vec2<Cartesian>.Zero, 0.1);
		AssertPosition(converter.ToGeo(cartesian), geo, 1e-5);
	}

	public void AssertPosition<T>(Vec2<T> actual, Vec2<T> expected, double within)
	where T : CoordinateSystem
	{
		Assert.That(actual.X, Is.EqualTo(expected.X).Within(within), nameof(actual.X));
		Assert.That(actual.Y, Is.EqualTo(expected.Y).Within(within), nameof(actual.Y));
	}
}

