using RestaurantService.Application.DTOs.RestaurantDTOs;
using RestaurantService.Domain.Entities;
using RestaurantService.Domain.Interfaces;

namespace RestaurantService.Application.UseCases.RestaurantUseCases;

public class CreateRestaurantUseCase
{
    private readonly IUnitOfWork _unitOfWork;

    public CreateRestaurantUseCase(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<RestaurantResponseDto> ExecuteAsync(CreateRestaurantDto dto)
    {
        var restaurant = new Restaurant
        {
            Name = dto.Name,
            Description = dto.Description,
            Address = dto.Address,
            PhoneNumber = dto.PhoneNumber,
            ImageUrl = dto.ImageUrl,
            OpeningHours = dto.OpeningHours,
            IsActive = true,
        };

        await _unitOfWork.Restaurants.AddAsync(restaurant);
        await _unitOfWork.SaveChangesAsync();

        return new RestaurantResponseDto(
            restaurant.Id,
            restaurant.Name,
            restaurant.Description,
            restaurant.Address,
            restaurant.PhoneNumber,
            restaurant.ImageUrl,
            restaurant.OpeningHours,
            restaurant.Rating,
            restaurant.IsActive,
            restaurant.CreatedAt,
            restaurant.UpdatedAt
        );
    }
}
