namespace RestaurantService.Application.DTOs.MenuDTOs;

public record MenuResponseDto(
    int Id,
    int RestaurantId,
    string Name,
    string? Description,
    bool IsActive,
    DateTime CreatedAt,
    DateTime UpdatedAt
);
