

using Findiger.Backend.Tracking;
using Newtonsoft.Json;

namespace Findiger.Backend;


record Scan {
	[JsonProperty("r")]
	public IReadOnlyList<int> Rssis {get; init;}
	public double AverageRssi => ((double)Rssis.Sum()) / Rssis.Count;
}
record StationEvent {
	[JsonProperty("m")]
	public IReadOnlyList<double> M { get; init; }
	
	public Vec2<Geo> Coordinates => new Vec2<Geo>(M[0], M[1]);
	
	[JsonProperty("s")]
	public string StationId { get; init; }
	
	[JsonProperty("e")]
	public IReadOnlyDictionary<string, Scan> Scans {get; init; }
}