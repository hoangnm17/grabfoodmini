using RestaurantService.Application.DTOs.DishDTOs;
using RestaurantService.Application.Mappings;
using RestaurantService.Domain.Interfaces;

namespace RestaurantService.Application.UseCases.DishUseCases;

public class GetAllDishesUseCase
{
    private readonly IUnitOfWork _unitOfWork;

    public GetAllDishesUseCase(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<IEnumerable<DishResponseDto>> ExecuteAsync(int? categoryId = null)
    {
        var dishes = await _unitOfWork.Dishes.GetAllAsync(categoryId);
        return dishes.Select(DishMapping.ToResponseDto);
    }
}
