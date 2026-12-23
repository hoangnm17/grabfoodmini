namespace PaymentService.Domain;

public class Payment
{
    public string OrderId { get; set; } = "";
    public string ReservationId { get; set; } = "";
    public string AmountMinor { get; set; } = "0";
    public string Currency { get; set; } = "VND";
    public string Method { get; set; } = "";
    public string State { get; set; } = "READY";
    public bool CancelRequested { get; set; }
    public bool CompensationReported { get; set; }
    public string CorrelationId { get; set; } = "";
    public string? CausationId { get; set; }
    public string? LeaseOwner { get; set; }
    public DateTime? LeaseUntil { get; set; }
    public DateTime NextAttemptAt { get; set; } = DateTime.UtcNow;
    public DateTime? Deadline { get; set; }
    public int RefundAttempts { get; set; }
    public byte[] Version { get; set; } = [];
    public bool IsFinal => State is "VOIDED" or "REFUNDED" or "FAILED";

    public void RequestCancel()
    {
        CancelRequested = true;
        if (State == "READY" && LeaseOwner == null)
            State = "VOIDED";
        if (State == "SUCCEEDED")
            State = "REFUND_PENDING";
    }
}
