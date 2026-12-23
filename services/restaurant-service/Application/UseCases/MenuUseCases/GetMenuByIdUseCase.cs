using RestaurantService.Application.DTOs.MenuDTOs;
using RestaurantService.Domain.Interfaces;

namespace RestaurantService.Application.UseCases.MenuUseCases;

public class GetMenuByIdUseCase
{
    private readonly IUnitOfWork _unitOfWork;

    public GetMenuByIdUseCase(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<MenuResponseDto?> ExecuteAsync(int id)
    {
        var menu = await _unitOfWork.Menus.GetByIdAsync(id);
        if (menu is null)
            return null;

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
