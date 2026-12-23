using RestaurantService.Application.DTOs.MenuDTOs;
using RestaurantService.Domain.Interfaces;

namespace RestaurantService.Application.UseCases.MenuUseCases;

public class GetAllMenusUseCase
{
    private readonly IUnitOfWork _unitOfWork;

    public GetAllMenusUseCase(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<IEnumerable<MenuResponseDto>> ExecuteAsync(int? restaurantId = null)
    {
        var menus = await _unitOfWork.Menus.GetAllAsync(restaurantId);

        return menus.Select(m => new MenuResponseDto(
            m.Id,
            m.RestaurantId,
            m.Name,
            m.Description,
            m.IsActive,
            m.CreatedAt,
            m.UpdatedAt
        ));
    }
}
