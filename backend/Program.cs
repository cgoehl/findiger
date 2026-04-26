using backend;
using Findiger.Backend.Auth;
using Findiger.Backend.Tracking;
using Microsoft.AspNetCore.Identity;
using MQTTnet.AspNetCore;
using NLog.Extensions.Logging;

namespace Findiger.Backend;

public static class Backend
{
	public static async Task Main()
	{
		/*
		 * This sample starts a minimal ASP.NET Webserver including a hosted MQTT server.
		 */
		var builder = Host.CreateDefaultBuilder(Array.Empty<string>())
				.ConfigureWebHostDefaults(
						webBuilder =>
						{
							webBuilder.UseKestrel(
											o =>
											{
												// This will allow MQTT connections based on TCP port 1883.
												o.ListenAnyIP(1883, l => l.UseMqtt());

												// This will allow MQTT connections based on HTTP WebSockets with URI "localhost:5000/mqtt"
												// See code below for URI configuration.
												o.ListenAnyIP(5000); // Default HTTP pipeline
											});

							webBuilder.UseStartup<Startup>();
						});

		var host = builder.Build();

		        // Seed admin user and roles
        using (var scope = host.Services.CreateScope())
        {
            await scope.ServiceProvider.GetService<SeedUserTask>().Execute();
        }

		using (var scope = host.Services.CreateScope())
		{
			await scope.ServiceProvider.GetServices<IStartupTask>().DoForEach(async st => await st.Execute());
		}

		await host.RunAsync();
	}

	sealed class Startup
	{
		private readonly IConfiguration Configuration;

		public Startup(IConfiguration configuration)
		{
			Configuration = configuration;
		}

		public void Configure(IApplicationBuilder app, IWebHostEnvironment environment, MqttController mqttController)
		{
			app.UseRouting();
			app.UseAuthentication(); // This need to be added before UseAuthorization()	
			app.UseAuthorization();

			app.UseEndpoints(
					endpoints =>
					{
						endpoints.MapConnectionHandler<MqttConnectionHandler>(
											"/api/mqtt",
											httpConnectionDispatcherOptions => httpConnectionDispatcherOptions.WebSockets.SubProtocolSelector =
													protocolList => protocolList.FirstOrDefault() ?? string.Empty);
						endpoints.MapControllers();
					});

			app.UseMqttServer(
					server =>
					{
						mqttController.Attach(server);
					});
			app.UseFileServer();
		}

		public void ConfigureServices(IServiceCollection services)
		{
			var autoConfig = new AuthConfig(Configuration);
			autoConfig.Apply(services);

			services.AddHostedMqttServer(
					optionsBuilder =>
					{
						optionsBuilder.WithDefaultEndpoint();
					});

			services.AddMqttConnectionHandler();
			services.AddConnections();

			services.AddNLog();

			services.AddSingleton<MqttController>();
			services.AddSingleton<Floorplan>();
			services.AddSingleton<IClock, Clock>();
			services.AddSingleton<IConfig, Config>();
			services.AddScoped<SeedUserTask, SeedUserTask>();
		}
	}
}