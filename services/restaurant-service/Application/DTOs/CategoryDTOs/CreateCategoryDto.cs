using System.ComponentModel.DataAnnotations;

namespace RestaurantService.Application.DTOs.CategoryDTOs;

public class CreateCategoryDto
{
    public int? MenuId { get; set; }
    public int? RestaurantId { get; set; }

    [Required]
    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(500)]
    public string? Description { get; set; }

    [MaxLength(255)]
    public string? ImageUrl { get; set; }

    public int DisplayOrder { get; set; } = 0;

    public bool IsActive { get; set; } = true;
}
