using RestaurantService.Application.DTOs.CategoryDTOs;
using RestaurantService.Application.Mappings;
using RestaurantService.Domain.Entities;
using RestaurantService.Domain.Interfaces;

namespace RestaurantService.Application.UseCases.CategoryUseCases;

public class CreateCategoryUseCase
{
    private readonly IUnitOfWork _unitOfWork;

    public CreateCategoryUseCase(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<CategoryResponseDto> ExecuteAsync(CreateCategoryDto dto)
    {
        var category = new Category
        {
            Name = dto.Name,
            Description = dto.Description,
            ImageUrl = dto.ImageUrl,
            IsActive = dto.IsActive
        };

        var created = await _unitOfWork.Categories.CreateAsync(category);
        await _unitOfWork.SaveChangesAsync();

        return CategoryMapping.ToResponseDto(created);
    }
}
