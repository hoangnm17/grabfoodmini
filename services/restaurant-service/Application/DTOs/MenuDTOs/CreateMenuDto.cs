namespace RestaurantService.Application.DTOs.MenuDTOs;

public record CreateMenuDto(int RestaurantId, string Name, string? Description);
