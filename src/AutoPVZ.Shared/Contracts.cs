namespace AutoPVZ.Shared;

public sealed record CreateOrderRequest(
    string ItemName,
    string ParcelCode,
    string Cell,
    bool IsOversized,
    string PaymentType);

public sealed record ScanRequest(string Code);
public sealed record ParcelScanRequest(string OrderId, string Code);

public sealed record OrderDto(
    string Id,
    string CustomerCode,
    string ParcelCode,
    string ItemName,
    string Cell,
    bool IsOversized,
    string PaymentType,
    string Status,
    DateTimeOffset CreatedAt,
    string Note);

public sealed record ApiMessage(bool Ok, string Message, OrderDto? Order = null);

public sealed record EventDto(DateTimeOffset Time, string Level, string Message);

public sealed class StoreState
{
    public List<OrderDto> Orders { get; set; } = new();
    public List<EventDto> Events { get; set; } = new();
}
