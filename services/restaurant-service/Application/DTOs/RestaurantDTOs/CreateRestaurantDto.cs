namespace RestaurantService.Application.DTOs.RestaurantDTOs;

public record CreateRestaurantDto(
    string Name,
    string? Description,
    string Address,
    string? PhoneNumber,
    string? ImageUrl,
    string? OpeningHours
);
