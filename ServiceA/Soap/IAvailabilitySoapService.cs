using CoreWCF;
using System.Runtime.Serialization;

namespace ServiceA.Soap;

[ServiceContract]
public interface IAvailabilitySoapService
{
    [OperationContract(Name = "GetAvailability")]
    Task<AvailabilitySoapResponse> GetAvailabilityAsync(
        AvailabilitySoapRequest request);
}

[DataContract]
public class AvailabilitySoapRequest
{
    [DataMember(Order = 1)]
    public string ResourceId { get; set; } = string.Empty;
}

[DataContract]
public class AvailabilitySoapResponse
{
    [DataMember(Order = 1)]
    public string ResourceId { get; set; } = string.Empty;

    [DataMember(Order = 2)]
    public int TotalCapacity { get; set; }

    [DataMember(Order = 3)]
    public int AvailableSeats { get; set; }
}