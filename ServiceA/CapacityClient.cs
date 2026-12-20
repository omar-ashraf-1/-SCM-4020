
using Grpc.Net.Client;
using ServiceB;

namespace ServiceA;

public class CapacityClient
{
    private readonly CapacityService.CapacityServiceClient _client;

public CapacityClient(IConfiguration configuration)
{
    AppContext.SetSwitch(
        "System.Net.Http.SocketsHttpHandler.Http2UnencryptedSupport", true);

    var address = configuration["Grpc:ServiceBAddress"]
                  ?? "http://127.0.0.1:5292";

    var channel = GrpcChannel.ForAddress(address);

    _client = new CapacityService.CapacityServiceClient(channel);

    }

    public async Task<AvailabilityResponse> GetAvailability(string resourceId)
    {
        return await _client.GetAvailabilityAsync(
            new AvailabilityRequest { ResourceId = resourceId });
    }

    public async Task<SeatResponse> ReserveSeats(string resourceId, int seats)
    {
        return await _client.ReserveSeatsAsync(
            new SeatRequest { ResourceId = resourceId, Seats = seats });
    }

    public async Task<SeatResponse> ReleaseSeats(string resourceId, int seats)
    {
        return await _client.ReleaseSeatsAsync(
            new SeatRequest { ResourceId = resourceId, Seats = seats });
    }

    public async Task<ResetResponse> Reset() => await _client.ResetCapacityAsync(new ResetRequest { Confirm = true });
}
