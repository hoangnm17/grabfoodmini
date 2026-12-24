namespace RestaurantService.Domain.Entities;

public class Restaurant : EntityBase
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string Address { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public string? ImageUrl { get; set; }

    public bool IsActive { get; set; } = true;
    public string? OpeningHours { get; set; }
    public decimal Rating { get; set; } = 5.0m;

    public ICollection<Menu> Menus { get; set; } = new List<Menu>();
    public ICollection<Dish> Dishes { get; set; } = new List<Dish>();
}
