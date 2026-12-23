namespace PaymentService.Infrastructure;

// Mock external ledger is deliberately durable and separate from the business transaction.
// Replace adapter for a real provider; these records are not a real payment integration.
public class ProviderOperation
{
    public string Key { get; set; } = "";
    public string State { get; set; } = "";
    public string AmountMinor { get; set; } = "0";
    public string Currency { get; set; } = "VND";
    public DateTime? SettleAt { get; set; }
    public int RefundCalls { get; set; }
}

public class MockScenario
{
    public string OrderId { get; set; } = "";
    public string Mode { get; set; } = "success";
}
