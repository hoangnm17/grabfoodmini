using RestaurantService.Application.DTOs.CategoryDTOs;
using RestaurantService.Domain.Entities;

namespace RestaurantService.Application.Mappings;

public static class CategoryMapping
{
    public static CategoryResponseDto ToResponseDto(this Category category)
    {
        return new CategoryResponseDto
        {
            Id = category.Id,
            Name = category.Name,
            Description = category.Description,
            ImageUrl = category.ImageUrl,
            IsActive = category.IsActive,
            CreatedAt = category.CreatedAt,
            UpdatedAt = category.UpdatedAt
        };
    }
}
