using CoreWCF;
using Grpc.Core;

namespace ServiceA.Soap;

public class AvailabilitySoapService : IAvailabilitySoapService
{
    private readonly CapacityClient _capacityClient;

    public AvailabilitySoapService(CapacityClient capacityClient)
    {
        _capacityClient = capacityClient;
    }

    public async Task<AvailabilitySoapResponse> GetAvailabilityAsync(
        AvailabilitySoapRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.ResourceId))
        {
            throw new FaultException("Resource ID is required.");
        }

        try
        {
            var result = await _capacityClient.GetAvailability(
                request.ResourceId);

            return new AvailabilitySoapResponse
            {
                ResourceId = result.ResourceId,
                TotalCapacity = result.TotalCapacity,
                AvailableSeats = result.AvailableSeats
            };
        }
        catch (RpcException ex) when (
            ex.StatusCode == StatusCode.NotFound)
        {
            throw new FaultException("Invalid Resource ID.");
        }
    }
}