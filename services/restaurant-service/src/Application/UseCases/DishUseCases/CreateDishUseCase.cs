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

    public async Task<DishResponseDto?> ExecuteAsync(CreateDishDto dto)
    {
        var categoryExists = await _unitOfWork.Categories.ExistsAsync(dto.CategoryId);
        if (!categoryExists)
        {
            throw new InvalidOperationException($"Category with ID {dto.CategoryId} does not exist.");
        }

        var dish = new Dish
        {
            Name = dto.Name,
            Description = dto.Description,
            Price = dto.Price,
            ImageUrl = dto.ImageUrl,
            Unit = dto.Unit,
            IsAvailable = dto.IsAvailable,
            CategoryId = dto.CategoryId
        };

        var created = await _unitOfWork.Dishes.CreateAsync(dish);
        await _unitOfWork.SaveChangesAsync();

        return DishMapping.ToResponseDto(created);
    }
}
