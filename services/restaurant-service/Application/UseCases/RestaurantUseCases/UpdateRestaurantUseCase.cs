using RestaurantService.Application.DTOs.RestaurantDTOs;
using RestaurantService.Domain.Interfaces;

namespace RestaurantService.Application.UseCases.RestaurantUseCases;

public class UpdateRestaurantUseCase
{
    private readonly IUnitOfWork _unitOfWork;

    public UpdateRestaurantUseCase(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<RestaurantResponseDto?> ExecuteAsync(int id, UpdateRestaurantDto dto)
    {
        var restaurant = await _unitOfWork.Restaurants.GetByIdAsync(id);
        if (restaurant is null)
            return null;

        restaurant.Name = dto.Name;
        restaurant.Description = dto.Description;
        restaurant.Address = dto.Address;
        restaurant.PhoneNumber = dto.PhoneNumber;
        restaurant.ImageUrl = dto.ImageUrl;
        restaurant.OpeningHours = dto.OpeningHours;
        restaurant.IsActive = dto.IsActive;

        _unitOfWork.Restaurants.Update(restaurant);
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
