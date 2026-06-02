using RestaurantService.Application.DTOs.CategoryDTOs;
using RestaurantService.Application.Mappings;
using RestaurantService.Domain.Interfaces;

namespace RestaurantService.Application.UseCases.CategoryUseCases;

public class GetCategoryByIdUseCase
{
    private readonly IUnitOfWork _unitOfWork;

    public GetCategoryByIdUseCase(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<CategoryResponseDto?> ExecuteAsync(int id)
    {
        var category = await _unitOfWork.Categories.GetByIdAsync(id);
        return category is null ? null : CategoryMapping.ToResponseDto(category);
    }
}
