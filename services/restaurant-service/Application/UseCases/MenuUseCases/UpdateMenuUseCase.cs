using RestaurantService.Application.DTOs.MenuDTOs;
using RestaurantService.Domain.Interfaces;

namespace RestaurantService.Application.UseCases.MenuUseCases;

public class UpdateMenuUseCase
{
    private readonly IUnitOfWork _unitOfWork;

    public UpdateMenuUseCase(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<MenuResponseDto?> ExecuteAsync(int id, UpdateMenuDto dto)
    {
        var menu = await _unitOfWork.Menus.GetByIdAsync(id);
        if (menu is null)
            return null;

        menu.Name = dto.Name;
        menu.Description = dto.Description;
        menu.IsActive = dto.IsActive;

        _unitOfWork.Menus.Update(menu);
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
