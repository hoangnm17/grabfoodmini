using RestaurantService.Application.DTOs.CategoryDTOs;
using RestaurantService.Application.DTOs.DishDTOs;
using RestaurantService.Application.DTOs.MenuDTOs;
using RestaurantService.Domain.Interfaces;

namespace RestaurantService.Application.UseCases.MenuUseCases;

public class GetFullMenuByRestaurantUseCase
{
    private readonly IUnitOfWork _unitOfWork;

    public GetFullMenuByRestaurantUseCase(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<FullMenuResponseDto?> ExecuteAsync(int menuId)
    {
        var menu = await _unitOfWork.Menus.GetFullMenuAsync(menuId);
        if (menu is null)
            return null;

        var categoriesDto = menu
            .Categories.Select(c => new CategoryResponseDto
            {
                Id = c.Id,
                MenuId = c.MenuId,
                RestaurantId = c.RestaurantId,
                Name = c.Name,
                Description = c.Description,
                ImageUrl = c.ImageUrl,
                DisplayOrder = c.DisplayOrder,
                IsActive = c.IsActive,
                CreatedAt = c.CreatedAt,
                UpdatedAt = c.UpdatedAt,
                Dishes = c
                    .Dishes.Select(d => new DishResponseDto
                    {
                        Id = d.Id,
                        RestaurantId = d.RestaurantId,
                        CategoryId = d.CategoryId,
                        CategoryName = c.Name,
                        Name = d.Name,
                        Description = d.Description,
                        Price = d.Price,
                        ImageUrl = d.ImageUrl,
                        IsAvailable = d.IsAvailable,
                        StockQuantity = d.StockQuantity,
                        Unit = d.Unit,
                        CreatedAt = d.CreatedAt,
                        UpdatedAt = d.UpdatedAt,
                    })
                    .ToList(),
            })
            .ToList();

        return new FullMenuResponseDto(
            menu.Id,
            menu.RestaurantId,
            menu.Restaurant?.Name ?? string.Empty,
            menu.Name,
            menu.Description,
            menu.IsActive,
            categoriesDto
        );
    }
}
