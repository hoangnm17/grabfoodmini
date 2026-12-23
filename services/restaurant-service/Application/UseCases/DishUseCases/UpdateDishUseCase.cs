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
        var dish = await _unitOfWork.Dishes.GetByIdAsync(id);
        if (dish is null)
            return null;

        var category = await _unitOfWork.Categories.GetByIdAsync(dto.CategoryId);
        if (category is null)
        {
            throw new InvalidOperationException(
                $"Category with ID {dto.CategoryId} does not exist."
            );
        }

        dish.CategoryId = dto.CategoryId;
        dish.Name = dto.Name;
        dish.Description = dto.Description;
        dish.Price = dto.Price;
        dish.ImageUrl = dto.ImageUrl;
        dish.Unit = dto.Unit;
        dish.StockQuantity = dto.StockQuantity;
        dish.IsAvailable = dto.IsAvailable;

        _unitOfWork.Dishes.Update(dish);
        await _unitOfWork.SaveChangesAsync();

        return dish.ToResponseDto();
    }
}
