using MQTTnet;
using Newtonsoft.Json;

namespace Findiger.Backend.Tracking;

class Simulator
{
	public Simulator()
	{
		_coordinateConverter = new CoordinateConverter2(Translation);
	}

	private static readonly Vec2<Geo> Translation = new Vec2<Geo>(1215596, 6428273);
	private static readonly double Spread = 10;
	private readonly CoordinateConverter2 _coordinateConverter;
	private static BleMath _bleMath = new();


	private Dictionary<string, Vec2<Geo>> _stations = new(){
		{ "SimStation1", new Vec2<Geo>(-1, -1).Multiply(Spread).Add(Translation)},
		{ "SimStation2", new Vec2<Geo>(-1, 1).Multiply(Spread).Add(Translation)},
		{ "SimStation3", new Vec2<Geo>(1, -1).Multiply(Spread).Add(Translation)},
		{ "SimStation4", new Vec2<Geo>(1, 1).Multiply(Spread).Add(Translation)},
	};

	private IReadOnlyCollection<EmitterLocation<Geo>> GetEmitters(DateTimeOffset now)
	{
		var phi = now.Second / 60.0 * 2 * Math.PI;
		return [
			new ( new ("SimBeacon1"), new Vec2<Geo>(-2, -2).Multiply(Spread).Add(Translation)),
			new ( new ("SimBeacon2"), new Vec2<Geo>(-2, 2).Multiply(Spread).Add(Translation)),
			new ( new ("SimBeacon3"), new Vec2<Geo>(2, -2).Multiply(Spread).Add(Translation)),
			new ( new ("SimBeacon4"), new Vec2<Geo>(2, 2).Multiply(Spread).Add(Translation)),
			new ( new ("SimBeacon5"), new Vec2<Geo>(0.4, 0.4).Multiply(Spread).Add(Translation)),
			new ( new ("SimBeacon6"), new Vec2<Geo>(2.0 * Math.Cos(phi), 2.0 * Math.Sin(phi)).Multiply(Spread).Add(Translation)),
		];
	}

	public IReadOnlyCollection<StationEvent> GetStationEvents(DateTimeOffset now)
	{
		return _stations.Select(station =>
		{
			IReadOnlyDictionary<string, Scan> emitters = GetEmitters(now)
				.ToDictionary(
					el => el.Beacon.Id,
					el =>
					{
						var stationCartesian = _coordinateConverter.ToCartesian(station.Value);
						var emitterCartesian = _coordinateConverter.ToCartesian(el.Coordinate);
						var rssi = _bleMath.RssiFromDistance(stationCartesian.Distance(emitterCartesian), -50);
						return new Scan { Rssis = [(int)rssi] };
					});
			return new StationEvent
			{
				StationId = station.Key,
				Scans = emitters,
				M = [station.Value.X, station.Value.Y],
			};
		})
		.ToList();
	}



	public IReadOnlyCollection<MqttApplicationMessage> Update(DateTimeOffset now)
	{
		return GetStationEvents(now)
			.Select(e =>
			{
				var builder = new MqttApplicationMessageBuilder();
				return builder
							.WithTopic($"station/{e.StationId}")
							.WithPayload(JsonConvert.SerializeObject(e))
							.Build();
			})
			.ToList();
	}
}

