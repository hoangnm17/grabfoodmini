namespace RestaurantService.Domain.Entities;

public class OrderReservation
{
    public string OrderId { get; set; } = "";
    public string State { get; set; } = "HELD";
    public string ItemsJson { get; set; } = "[]";
    public string AmountMinor { get; set; } = "0";
    public string RestaurantId { get; set; } = "";
    public byte[] Version { get; set; } = [];
}
