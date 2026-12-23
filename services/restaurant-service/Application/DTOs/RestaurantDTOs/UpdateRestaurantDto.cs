namespace RestaurantService.Application.DTOs.RestaurantDTOs;

public record UpdateRestaurantDto(
    string Name,
    string? Description,
    string Address,
    string? PhoneNumber,
    string? ImageUrl,
    string? OpeningHours,
    bool IsActive
);
