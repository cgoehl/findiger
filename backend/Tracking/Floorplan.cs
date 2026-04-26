using System.Collections.Concurrent;

namespace Findiger.Backend.Tracking
{

	class DynamicCartesianSpace
	{
		private readonly ConcurrentDictionary<string, Vec2<Geo>> _stations = new();

		public void AddStation(StationEvent stationEvent)
		{

			if (_stations.TryAdd(stationEvent.StationId, stationEvent.Coordinates))
			{
				_converter = CoordinateConverter2.FromCoordinates(_stations.Values.ToList());
			}
		}

		private CoordinateConverter2 _converter = new(new (0,0));
		
		public Vec2<Cartesian> ToCartesian(Vec2<Geo> position) => _converter.ToCartesian(position);

		public Vec2<Geo> ToGeo(Vec2<Cartesian> position) => _converter.ToGeo(position);
	}
	class Floorplan
	{
		ConcurrentDictionary<EmitterId, List<EmitterScan>> _scanHistory = new();
		private TimeSpan _windowDuration = TimeSpan.FromSeconds(5);
		private NLateration _algo = new();
		private DynamicCartesianSpace _cartesianSpace = new();
		
		private IClock _clock;

		public Floorplan(IClock clock)
		{
			_clock = clock;
		}

		public void AddScans(StationEvent stationEvent)
		{
			_cartesianSpace.AddStation(stationEvent);
			var scans = stationEvent.Scans.Select(kv => new EmitterScan(
				new EmitterId(kv.Key), 
				_clock.Now(), 
				_cartesianSpace.ToCartesian(stationEvent.Coordinates), 
				kv.Value.AverageRssi));
			foreach (var scan in scans)
			{
				if (!_scanHistory.ContainsKey(scan.Beacon))
				{
					_scanHistory[scan.Beacon] = new();
				}
				_scanHistory[scan.Beacon].Add(scan);
			}
		}

		public FloorChanged Probe(DateTimeOffset now)
		{

			var t = _scanHistory.ToDictionary(
				kv => kv.Key,
				kv => kv.Value.Where(scan => (now - scan.TimeStamp) < _windowDuration)
				.ToList());
			_scanHistory = new(t);

			var lostEmitters = _scanHistory
				.Where(kv => kv.Value.Count == 0)
				.Select(kv => kv.Key)
				.ToList();
			lostEmitters.ForEach(emitter => _scanHistory.Remove(emitter, out _));

			var tracked = _scanHistory
				.Select(kv =>
				{
					var distances = kv.Value
						.Select(scan => new DistanceSample(scan.Location, scan.Distance))
						.ToList();
					var position = _algo.Calculate(distances);
					return new EmitterLocation<Geo>(kv.Key, _cartesianSpace.ToGeo(position));
				})
				.ToList();

			return new FloorChanged(now, lostEmitters, tracked);
		}
	}

	record EmitterId(string Id);
	// record Coordinate(double X, double Y)
	// {
	// 	public Coordinate Multiply(double s) => new(X * s, Y * s);
	// 	public Coordinate Add(Coordinate o) => new(X + o.X, Y + o.Y);
	// 	public double Distance(Coordinate o)
	// 	{
	// 		var dx = X - o.X;
	// 		var dy = Y - o.Y;
	// 		return Math.Sqrt(dx * dx + dy * dy);
	// 	}

	// 	public double Length => Distance(Zero);

	// 	public static Coordinate Zero {get;} = new Coordinate(0, 0);
	// }
	record EmitterScan(EmitterId Beacon, DateTimeOffset TimeStamp, Vec2<Cartesian> Location, double Rssi)
	{

		double? _distance;
		static readonly double MeasuredPower = -50;
		static readonly double N = 2.4;

		public double Distance
		{
			get
			{
				if (_distance == null)
				{
					_distance = Math.Pow(10.0, (MeasuredPower - Rssi) / (10 * N)) + double.Epsilon;
				}
				return _distance.Value;
			}
		}
	}

	record EmitterLocation<T>(EmitterId Beacon, Vec2<T> Coordinate) where T : CoordinateSystem;
	record FloorChanged(
		DateTimeOffset TimeStamp,
		IReadOnlyCollection<EmitterId> LostEmitters,
		IReadOnlyCollection<EmitterLocation<Geo>> TrackedEmitters
		);
}
