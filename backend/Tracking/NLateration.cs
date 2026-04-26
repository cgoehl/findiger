using NUnit;
using NUnit.Framework;

namespace Findiger.Backend.Tracking;

class Tests
{
	[Test]
	[TestCaseSource(nameof(Scenarios))]
	public void PerfectlyCenteredPoint(Scenario scenario)
	{
		var sut = new NLateration();
		var result = sut.Calculate(scenario.Samples);
		Assert.That(result.X, Is.EqualTo(scenario.ExpectedPosition.X).Within(1e-2));
		Assert.That(result.Y, Is.EqualTo(scenario.ExpectedPosition.Y).Within(1e-2));
	}

	static IEnumerable<Scenario> Scenarios()
	{
		return new[] {
			// Single sample with zero distance
			new Scenario(new [] { new DistanceSample(new (1, 2), 0) }, new (1, 2)),

			new Scenario(new [] {
					new DistanceSample(new (0, 0), 5),
					new DistanceSample(new (10, 0), 5)
			}, new (5, 0)),

			new Scenario(new [] {
					new DistanceSample(new (0, 0), 10),
					new DistanceSample(new (10, 0), 0)
			}, new (10, 0)),

			new Scenario(new [] {
					new DistanceSample(new (0, 0), 4),
					new DistanceSample(new (10, 0), 4)
			}, new (5, 0)),

			new Scenario(new [] {
					new DistanceSample(new (0, 0), 4),
					new DistanceSample(new (10, 0), 4),
					new DistanceSample(new (10, 10), 4),
					new DistanceSample(new (0, 10), 4),
			}, new (5, 5)),

			new Scenario(new [] {
					new DistanceSample(new (0, 0), new Vec2<Cartesian>(1, 1).Length()),
					new DistanceSample(new (10, 0), new Vec2<Cartesian>(11, 1).Length()),
					new DistanceSample(new (10, 10), new Vec2<Cartesian>(11, 11).Length()),
					new DistanceSample(new (0, 10), new Vec2<Cartesian>(1, 11).Length()),
			}, new (-1, -1)),
		};
	}

	public record Scenario(IReadOnlyList<DistanceSample> Samples, Vec2<Cartesian> ExpectedPosition)
	{
		public override string ToString()
		{
			return
				$"{string.Join(',', Samples.Select(sample => $"(x:{sample.Coordinate.X}|y:{sample.Coordinate.Y}|d:{sample.Distance}"))}=>({ExpectedPosition.X}, {ExpectedPosition.Y})";
		}
	}
}


record DistanceSample(Vec2<Cartesian> Coordinate, double Distance);
class NLateration
{
	public Vec2<Cartesian> Calculate(IReadOnlyList<DistanceSample> samples)
	{
		if (samples.Count == 0)
		{
			throw new ArgumentException("At least one sample is required.");
		}

		if (samples.Count == 1)
		{
			return samples[0].Coordinate;
		}

		// Initial guess for the position (average of all sample coordinates)
		double x = samples.Average(sample => sample.Coordinate.X);
		double y = samples.Average(sample => sample.Coordinate.Y);

		// Iterative optimization to minimize the error
		const double tolerance = 1e-3;
		const int maxIterations = 1000;
		int iteration = 0;

		while (iteration < maxIterations)
		{
			iteration++;

			// Calculate the gradients
			double gradientX = 0;
			double gradientY = 0;

			foreach (var sample in samples)
			{
				var dx = x - sample.Coordinate.X;
				var dy = y - sample.Coordinate.Y;
				var distance = Math.Sqrt(dx * dx + dy * dy);

				if (distance == 0)
				{
					continue; // Avoid division by zero
				}

				var error = distance - sample.Distance;
				gradientX += (error * dx) / distance;
				gradientY += (error * dy) / distance;
			}

			// Update the position using a small step size
			const double stepSize = 0.1;
			x -= stepSize * gradientX;
			y -= stepSize * gradientY;

			// Check for convergence
			if (Math.Abs(gradientX) < tolerance && Math.Abs(gradientY) < tolerance)
			{
				break;
			}
		}

		return new (x, y);
	}
}