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
            Name = dish.Name,
            Description = dish.Description,
            Price = dish.Price,
            ImageUrl = dish.ImageUrl,
            IsAvailable = dish.IsAvailable,
            Unit = dish.Unit,
            CategoryId = dish.CategoryId,
            CategoryName = dish.Category?.Name,
            CreatedAt = dish.CreatedAt,
            UpdatedAt = dish.UpdatedAt
        };
    }
}
