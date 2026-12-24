using RestaurantService.Application.DTOs.DishDTOs;

namespace RestaurantService.Application.DTOs.CategoryDTOs;

public class CategoryResponseDto
{
    public int Id { get; set; }
    public int? MenuId { get; set; }
    public int? RestaurantId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? ImageUrl { get; set; }
    public int DisplayOrder { get; set; }
    public bool IsActive { get; set; }
    public List<DishResponseDto> Dishes { get; set; } = new();
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
