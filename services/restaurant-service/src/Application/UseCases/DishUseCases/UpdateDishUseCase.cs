using RestaurantService.Application.DTOs.DishDTOs;
using RestaurantService.Application.Mappings;
using RestaurantService.Domain.Interfaces;

namespace RestaurantService.Application.UseCases.DishUseCases;

public class UpdateDishUseCase
{
    private readonly IUnitOfWork _unitOfWork;

    public UpdateDishUseCase(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<DishResponseDto?> ExecuteAsync(int id, UpdateDishDto dto)
    {
        var existing = await _unitOfWork.Dishes.GetByIdAsync(id);
        if (existing is null) return null;

        var categoryExists = await _unitOfWork.Categories.ExistsAsync(dto.CategoryId);
        if (!categoryExists)
        {
            throw new InvalidOperationException($"Category with ID {dto.CategoryId} does not exist.");
        }

        existing.Name = dto.Name;
        existing.Description = dto.Description;
        existing.Price = dto.Price;
        existing.ImageUrl = dto.ImageUrl;
        existing.Unit = dto.Unit;
        existing.IsAvailable = dto.IsAvailable;
        existing.CategoryId = dto.CategoryId;

        var updated = await _unitOfWork.Dishes.UpdateAsync(existing);
        await _unitOfWork.SaveChangesAsync();

        return DishMapping.ToResponseDto(updated);
    }
}
