using RestaurantService.Application.DTOs.DishDTOs;
using RestaurantService.Domain.Entities;

namespace RestaurantService.Application.Mappings;

public static class DishMapping
{
    public static DishResponseDto ToResponseDto(this Dish dish)
    {
        return new DishResponseDto
        {
            Id = dish.Id,
            RestaurantId = dish.RestaurantId,
            CategoryId = dish.CategoryId,
            CategoryName = dish.Category?.Name,
            Name = dish.Name,
            Description = dish.Description,
            Price = dish.Price,
            ImageUrl = dish.ImageUrl,
            IsAvailable = dish.IsAvailable,
            StockQuantity = dish.StockQuantity,
            Unit = dish.Unit,
            CreatedAt = dish.CreatedAt,
            UpdatedAt = dish.UpdatedAt,
        };
    }
}
