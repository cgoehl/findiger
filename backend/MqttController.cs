using backend;
using Findiger.Backend.Tracking;
using MQTTnet;
using MQTTnet.Protocol;
using MQTTnet.Server;
using Newtonsoft.Json;
using Microsoft.Extensions.Logging;

namespace Findiger.Backend;

sealed class MqttController : IDisposable
{
	private readonly Floorplan _floorPlan;
	private readonly IClock _clock;
	private readonly ILogger<MqttController> _logger;
	private readonly IDisposable _timer;
	private readonly Simulator _simulator;
	private MqttServer _server;
	private readonly bool _simulatorEnabled;

	public MqttController(Floorplan floorPlan, IClock clock, IConfig config, ILogger<MqttController> logger)
	{
		_floorPlan = floorPlan;
		_clock = clock;
		_logger = logger;
		_timer = clock.RunEvery(TimeSpan.FromSeconds(1), OnTimer);
		_simulator = new Simulator();
		_simulatorEnabled = config.Get(new SimulatorEnabled());
	}

	private void OnTimer()
	{
		var events = _floorPlan.Probe(_clock.Now());
		var builder = new MqttApplicationMessageBuilder();
		var floorplanMessage = builder
			.WithTopic("tracking/floorplan")
			.WithPayload(JsonConvert.SerializeObject(events))
			.Build();
		_server.InjectApplicationMessage(new InjectedMqttApplicationMessage(floorplanMessage));

		if (_simulatorEnabled)
		{
			var messages = _simulator.Update(_clock.Now());
			foreach (var message in messages)
			{
				_server.InjectApplicationMessage(new InjectedMqttApplicationMessage(message));
			}
		}
	}

	public Task OnClientConnected(ClientConnectedEventArgs eventArgs)
	{
		_logger.LogInformation("Client '{ClientId}' connected.", eventArgs.ClientId);
		return Task.CompletedTask;
	}


	public Task ValidateConnection(ValidatingConnectionEventArgs eventArgs)
	{
		_logger.LogInformation("Client '{ClientId}' wants to connect. Accepting!", eventArgs.ClientId);
		return Task.CompletedTask;
	}

	public Task OnPublished(InterceptingPublishEventArgs eventArgs)
	{
		_logger.LogInformation("Client '{ClientId}' published: '{Topic}'.", eventArgs.ClientId, eventArgs.ApplicationMessage.Topic);
	
		if (eventArgs.ApplicationMessage.Topic.StartsWith("station/"))
		{
			var payload = eventArgs.ApplicationMessage.ConvertPayloadToString();
			var stationEvent = JsonConvert.DeserializeObject<StationEvent>(payload);
		
			_floorPlan.AddScans(stationEvent);
		}

		return Task.CompletedTask;
	}

	internal void Attach(MqttServer server)
	{
		server.ValidatingConnectionAsync += ValidateConnection;
		server.ClientConnectedAsync += OnClientConnected;
		server.InterceptingPublishAsync += OnPublished;
		server.ClientDisconnectedAsync += OnClientDisconnected;
		_server = server;
	}

	private Task OnClientDisconnected(ClientDisconnectedEventArgs arg)
	{
		_logger.LogInformation("Client '{ClientId}' disconnected.", arg.ClientId);
		return Task.CompletedTask;
	}

	public void Dispose()
	{
		_timer.Dispose();
	}
}
