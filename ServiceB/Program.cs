using ServiceB;
using Microsoft.AspNetCore.Server.Kestrel.Core;

var builder = WebApplication.CreateBuilder(args);
var port = int.TryParse(Environment.GetEnvironmentVariable("GRPC_PORT"), out var configuredPort) ? configuredPort : 5292;
builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenAnyIP(port, listenOptions => listenOptions.Protocols = HttpProtocols.Http2);
});
builder.Services.AddGrpc();
var app = builder.Build();
app.MapGrpcService<CapacityGrpcService>();
app.MapGet("/", () => "Service B - Inventory/Capacity is running.");
app.Run();
