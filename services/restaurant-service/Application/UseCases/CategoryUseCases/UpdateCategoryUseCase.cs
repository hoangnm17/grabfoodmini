using RestaurantService.Application.DTOs.CategoryDTOs;
using RestaurantService.Application.Mappings;
using RestaurantService.Domain.Interfaces;

namespace RestaurantService.Application.UseCases.CategoryUseCases;

public class UpdateCategoryUseCase
{
    private readonly IUnitOfWork _unitOfWork;

    public UpdateCategoryUseCase(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<CategoryResponseDto?> ExecuteAsync(int id, UpdateCategoryDto dto)
    {
        var existing = await _unitOfWork.Categories.GetByIdAsync(id);
        if (existing is null)
            return null;

        existing.Name = dto.Name;
        existing.Description = dto.Description;
        existing.ImageUrl = dto.ImageUrl;
        existing.DisplayOrder = dto.DisplayOrder;
        existing.IsActive = dto.IsActive;

        _unitOfWork.Categories.Update(existing);
        await _unitOfWork.SaveChangesAsync();

        return existing.ToResponseDto();
    }
}
