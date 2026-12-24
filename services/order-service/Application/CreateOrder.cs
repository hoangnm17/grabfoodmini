namespace OrderService.Application;

public record CreateOrder(
    string RestaurantId,
    RequestedOrderItem[] Items,
    string Fulfillment = "DINE_IN",
    string PaymentMethod = "CASH",
    string? TableId = null
);

public record RequestedOrderItem(string? DishId, int Quantity, string? MenuItemId = null);
