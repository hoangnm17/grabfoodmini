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

    public async Task<IEnumerable<CategoryResponseDto>> ExecuteAsync()
    {
        var categories = await _unitOfWork.Categories.GetAllAsync();
        return categories.Select(CategoryMapping.ToResponseDto);
    }
}
