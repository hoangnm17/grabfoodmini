using RestaurantService.Application.DTOs.CategoryDTOs;
using RestaurantService.Application.Mappings;
using RestaurantService.Domain.Interfaces;

namespace RestaurantService.Application.UseCases.CategoryUseCases;

public class GetAllCategoriesUseCase
{
    private readonly IUnitOfWork _unitOfWork;

    public GetAllCategoriesUseCase(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<IEnumerable<CategoryResponseDto>> ExecuteAsync(
        int? menuId = null,
        int? restaurantId = null
    )
    {
        var categories = await _unitOfWork.Categories.GetAllAsync(menuId, restaurantId);
        return categories.Select(c => c.ToResponseDto());
    }
}
