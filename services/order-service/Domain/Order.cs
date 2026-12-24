namespace OrderService.Domain;

public class Order
{
    public string Id { get; set; } = "";
    public string OwnerId { get; set; } = "";
    public string RequestKey { get; set; } = "";
    public string RequestHash { get; set; } = "";
    public string RestaurantId { get; set; } = "";
    public string? TableId { get; set; }
    public string Fulfillment { get; set; } = "";
    public string PaymentMethod { get; set; } = "";
    public string ItemsJson { get; set; } = "[]";
    public string? SnapshotJson { get; set; }
    public string? ReservationId { get; set; }
    public string? AmountMinor { get; set; }
    public string? PaymentReservationId { get; set; }
    public string? PaymentAmountMinor { get; set; }
    public string? PaymentId { get; set; }
    public string Status { get; set; } = "PENDING";
    public string Reason { get; set; } = "";
    public string CancelTarget { get; set; } = "CANCELLED";
    public bool RestaurantReleased { get; set; }
    public bool PaymentReleased { get; set; }
    public DateTime Deadline { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public byte[] Version { get; set; } = [];

    public bool BeginCancel(string reason, bool rejected = false)
    {
        if (Status == "CONFIRMED")
            throw new InvalidOperationException(
                "Confirmed order cannot be cancelled by this Saga API"
            );
        if (Status != "PENDING")
            return false;
        Status = "CANCELLING";
        Reason = reason;
        CancelTarget = rejected ? "REJECTED" : "CANCELLED";
        return true;
    }

    public bool Confirm(DateTime now)
    {
        if (Status != "PENDING" || now >= Deadline || ReservationId == null || PaymentId == null)
            return false;
        if (ReservationId != PaymentReservationId || AmountMinor != PaymentAmountMinor)
            throw new InvalidOperationException("Payment snapshot mismatch");
        Status = "CONFIRMED";
        return true;
    }

    public bool CompleteCancel()
    {
        if (Status != "CANCELLING" || !RestaurantReleased || !PaymentReleased)
            return false;
        Status = CancelTarget;
        return true;
    }
}
