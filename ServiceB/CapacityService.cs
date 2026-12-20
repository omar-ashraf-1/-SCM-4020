
using Grpc.Core;

namespace ServiceB;

public class CapacityGrpcService : CapacityService.CapacityServiceBase
{
    private static readonly Dictionary<string, int> TotalCapacities = new()
    {
        ["4020-R1"] = 4040,
        ["4020-R2"] = 4045,
        ["4020-R3"] = 4050
    };

    private static readonly Dictionary<string, int> AvailableSeats = new()
    {
        ["4020-R1"] = 4040,
        ["4020-R2"] = 4045,
        ["4020-R3"] = 4050
    };

    private static readonly object LockObject = new();

    public override Task<AvailabilityResponse> GetAvailability(
        AvailabilityRequest request, ServerCallContext context)
    {
        lock (LockObject)
        {
            if (!AvailableSeats.TryGetValue(request.ResourceId, out int available))
                throw new RpcException(new Status(StatusCode.NotFound, "Resource not found"));

            return Task.FromResult(new AvailabilityResponse
            {
                ResourceId = request.ResourceId,
                TotalCapacity = TotalCapacities[request.ResourceId],
                AvailableSeats = available
            });
        }
    }

    public override Task<SeatResponse> ReserveSeats(
        SeatRequest request, ServerCallContext context)
    {
        lock (LockObject)
        {
            if (!AvailableSeats.ContainsKey(request.ResourceId))
                return Task.FromResult(Failure("Resource not found", 0));

            int available = AvailableSeats[request.ResourceId];

            if (request.Seats <= 0)
                return Task.FromResult(Failure("Invalid seat count", available));

            if (request.Seats > available)
                return Task.FromResult(Failure("Insufficient capacity", available));

            AvailableSeats[request.ResourceId] -= request.Seats;

            return Task.FromResult(new SeatResponse
            {
                Success = true,
                Message = "Seats reserved successfully",
                AvailableSeats = AvailableSeats[request.ResourceId]
            });
        }
    }

    public override Task<SeatResponse> ReleaseSeats(
        SeatRequest request, ServerCallContext context)
    {
        lock (LockObject)
        {
            if (!AvailableSeats.ContainsKey(request.ResourceId))
                return Task.FromResult(Failure("Resource not found", 0));

            int available = AvailableSeats[request.ResourceId];
            int total = TotalCapacities[request.ResourceId];

            if (request.Seats <= 0)
                return Task.FromResult(Failure("Invalid seat count", available));

            if (available + request.Seats > total)
                return Task.FromResult(Failure("Cannot release more seats than reserved", available));

            AvailableSeats[request.ResourceId] += request.Seats;

            return Task.FromResult(new SeatResponse
            {
                Success = true,
                Message = "Seats released successfully",
                AvailableSeats = AvailableSeats[request.ResourceId]
            });
        }
    }


    public override Task<ResetResponse> ResetCapacity(ResetRequest request, ServerCallContext context)
    {
        if (!request.Confirm) return Task.FromResult(new ResetResponse { Success = false, Message = "Confirmation required" });
        lock (LockObject)
        {
            foreach (var item in TotalCapacities) AvailableSeats[item.Key] = item.Value;
            return Task.FromResult(new ResetResponse { Success = true, Message = "Initial capacities restored" });
        }
    }

    private static SeatResponse Failure(string message, int available)
    {
        return new SeatResponse
        {
            Success = false,
            Message = message,
            AvailableSeats = available
        };
    }
}
