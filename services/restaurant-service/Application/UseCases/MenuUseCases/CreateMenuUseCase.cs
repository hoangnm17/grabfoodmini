using RestaurantService.Application.DTOs.MenuDTOs;
using RestaurantService.Domain.Entities;
using RestaurantService.Domain.Interfaces;

namespace RestaurantService.Application.UseCases.MenuUseCases;

public class CreateMenuUseCase
{
    private readonly IUnitOfWork _unitOfWork;

    public CreateMenuUseCase(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<MenuResponseDto> ExecuteAsync(CreateMenuDto dto)
    {
        var restaurant = await _unitOfWork.Restaurants.GetByIdAsync(dto.RestaurantId);
        if (restaurant is null)
        {
            throw new InvalidOperationException(
                $"Restaurant with ID {dto.RestaurantId} does not exist."
            );
        }

        var menu = new Menu
        {
            RestaurantId = dto.RestaurantId,
            Name = dto.Name,
            Description = dto.Description,
            IsActive = true,
        };

        await _unitOfWork.Menus.AddAsync(menu);
        await _unitOfWork.SaveChangesAsync();

        return new MenuResponseDto(
            menu.Id,
            menu.RestaurantId,
            menu.Name,
            menu.Description,
            menu.IsActive,
            menu.CreatedAt,
            menu.UpdatedAt
        );
    }
}
