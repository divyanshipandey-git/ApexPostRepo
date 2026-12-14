using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ApexPost.Courier.Offline.Console;
using ApexPost.Courier.Offline.Persistence;
using ApexPost.Courier.Offline.Services;

var services = new ServiceCollection();
services.AddLogging(builder => builder
    .AddConsole()
    .SetMinimumLevel(LogLevel.Information));

using var serviceProvider = services.BuildServiceProvider();
var logger = serviceProvider.GetRequiredService<ILogger<CourierDatabase>>();

using var database = new CourierDatabase(logger: logger);
var scanRepository = new CouchbaseScanRepository(database);
var outboxService = new OutboxService(scanRepository, new FakeShipmentUploader(0.1));

await new ConsoleHarness(database, scanRepository, outboxService).RunAsync();
