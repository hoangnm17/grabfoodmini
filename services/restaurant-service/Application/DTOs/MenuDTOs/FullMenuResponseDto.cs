using RestaurantService.Application.DTOs.CategoryDTOs;

namespace RestaurantService.Application.DTOs.MenuDTOs;

public record FullMenuResponseDto(
    int Id,
    int RestaurantId,
    string RestaurantName,
    string Name,
    string? Description,
    bool IsActive,
    List<CategoryResponseDto> Categories
);
