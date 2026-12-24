namespace RestaurantService.Domain.Entities;

public class DishOption : EntityBase
{
    public int Id { get; set; }
    public int DishOptionGroupId { get; set; }
    public DishOptionGroup DishOptionGroup { get; set; } = null!;
    public string Name { get; set; } = string.Empty;
    public decimal AdditionalPrice { get; set; } = 0.0m;

    public bool IsAvailable { get; set; } = true;
}
