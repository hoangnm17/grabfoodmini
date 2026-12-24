namespace RestaurantService.Application.DTOs.RestaurantDTOs;

public record RestaurantResponseDto(
    int Id,
    string Name,
    string? Description,
    string Address,
    string? PhoneNumber,
    string? ImageUrl,
    string? OpeningHours,
    decimal Rating,
    bool IsActive,
    DateTime CreatedAt,
    DateTime UpdatedAt
);
