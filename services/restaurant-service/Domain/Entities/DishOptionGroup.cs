namespace RestaurantService.Domain.Entities;

public class DishOptionGroup : EntityBase
{
    public int Id { get; set; }
    public int DishId { get; set; }
    public Dish Dish { get; set; } = null!;
    public string Name { get; set; } = string.Empty;

    public bool IsRequired { get; set; } = false;

    public int MinSelection { get; set; } = 0;
    public int MaxSelection { get; set; } = 1;

    public ICollection<DishOption> Options { get; set; } = new List<DishOption>();
}
