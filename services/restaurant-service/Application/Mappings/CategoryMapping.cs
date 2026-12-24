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
            MenuId = category.MenuId,
            RestaurantId = category.RestaurantId,
            Name = category.Name,
            Description = category.Description,
            ImageUrl = category.ImageUrl,
            DisplayOrder = category.DisplayOrder,
            IsActive = category.IsActive,
            Dishes = category.Dishes?.Select(d => d.ToResponseDto()).ToList() ?? new(),
            CreatedAt = category.CreatedAt,
            UpdatedAt = category.UpdatedAt,
        };
    }
}
