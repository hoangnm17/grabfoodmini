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
            MenuId = dto.MenuId,
            RestaurantId = dto.RestaurantId,
            Name = dto.Name,
            Description = dto.Description,
            ImageUrl = dto.ImageUrl,
            DisplayOrder = dto.DisplayOrder,
            IsActive = dto.IsActive,
        };

        await _unitOfWork.Categories.AddAsync(category);
        await _unitOfWork.SaveChangesAsync();

        return category.ToResponseDto();
    }
}
