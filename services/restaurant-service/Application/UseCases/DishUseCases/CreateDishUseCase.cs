using RestaurantService.Application.DTOs.DishDTOs;
using RestaurantService.Application.Mappings;
using RestaurantService.Domain.Entities;
using RestaurantService.Domain.Interfaces;

namespace RestaurantService.Application.UseCases.DishUseCases;

public class CreateDishUseCase
{
    private readonly IUnitOfWork _unitOfWork;

    public CreateDishUseCase(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<DishResponseDto> ExecuteAsync(CreateDishDto dto)
    {
        var category = await _unitOfWork.Categories.GetByIdAsync(dto.CategoryId);
        if (category is null)
        {
            throw new InvalidOperationException(
                $"Category with ID {dto.CategoryId} does not exist."
            );
        }

        var restaurant = await _unitOfWork.Restaurants.GetByIdAsync(dto.RestaurantId);
        if (restaurant is null)
        {
            throw new InvalidOperationException(
                $"Restaurant with ID {dto.RestaurantId} does not exist."
            );
        }

        var dish = new Dish
        {
            RestaurantId = dto.RestaurantId,
            CategoryId = dto.CategoryId,
            Name = dto.Name,
            Description = dto.Description,
            Price = dto.Price,
            ImageUrl = dto.ImageUrl,
            Unit = dto.Unit,
            StockQuantity = dto.StockQuantity,
            IsAvailable = dto.IsAvailable,
        };

        await _unitOfWork.Dishes.AddAsync(dish);
        await _unitOfWork.SaveChangesAsync();

        return dish.ToResponseDto();
    }
}
