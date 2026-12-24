namespace RestaurantService.Domain.Entities;

public class Dish : EntityBase
{
    public int Id { get; set; }
    public int RestaurantId { get; set; }
    public Restaurant Restaurant { get; set; } = null!;

    public int CategoryId { get; set; }
    public Category Category { get; set; } = null!;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public decimal Price { get; set; }
    public string? ImageUrl { get; set; }

    public bool IsAvailable { get; set; } = true;

    public int StockQuantity { get; set; } = 100;
    public string? Unit { get; set; }

    public ICollection<DishOptionGroup> OptionGroups { get; set; } = new List<DishOptionGroup>();
}
