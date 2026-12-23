namespace RestaurantService.Domain.Entities;

public class Category : EntityBase
{
    public int Id { get; set; }

    public int? MenuId { get; set; }
    public Menu? Menu { get; set; }

    public int? RestaurantId { get; set; }
    public Restaurant? Restaurant { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? ImageUrl { get; set; }

    public int DisplayOrder { get; set; } = 0;

    public bool IsActive { get; set; } = true;

    public ICollection<Dish> Dishes { get; set; } = new List<Dish>();
}
