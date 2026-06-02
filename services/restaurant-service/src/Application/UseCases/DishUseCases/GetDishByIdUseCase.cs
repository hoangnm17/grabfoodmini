using RestaurantService.Application.DTOs.DishDTOs;
using RestaurantService.Application.Mappings;
using RestaurantService.Domain.Interfaces;

namespace RestaurantService.Application.UseCases.DishUseCases;

public class GetDishByIdUseCase
{
    private readonly IUnitOfWork _unitOfWork;

    public GetDishByIdUseCase(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<DishResponseDto?> ExecuteAsync(int id)
    {
        var dish = await _unitOfWork.Dishes.GetByIdAsync(id);
        return dish is null ? null : DishMapping.ToResponseDto(dish);
    }
}
