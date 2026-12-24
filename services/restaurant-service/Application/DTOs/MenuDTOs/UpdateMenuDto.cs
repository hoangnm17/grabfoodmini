namespace RestaurantService.Application.DTOs.MenuDTOs;

public record UpdateMenuDto(string Name, string? Description, bool IsActive);
