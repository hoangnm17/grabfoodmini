using System.ComponentModel.DataAnnotations;

namespace RestaurantService.Application.DTOs.DishDTOs;

public class CreateDishDto
{
    [Required]
    public int RestaurantId { get; set; }

    [Required]
    public int CategoryId { get; set; }

    [Required]
    [MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(1000)]
    public string? Description { get; set; }

    [Required]
    [Range(0.01, double.MaxValue, ErrorMessage = "Price must be greater than 0")]
    public decimal Price { get; set; }

    [MaxLength(500)]
    public string? ImageUrl { get; set; }

    [MaxLength(50)]
    public string? Unit { get; set; }

    public int StockQuantity { get; set; } = 100;

    public bool IsAvailable { get; set; } = true;
}
