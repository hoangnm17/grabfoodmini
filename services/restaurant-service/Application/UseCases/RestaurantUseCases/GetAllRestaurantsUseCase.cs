using RestaurantService.Application.DTOs.RestaurantDTOs;
using RestaurantService.Domain.Interfaces;

namespace RestaurantService.Application.UseCases.RestaurantUseCases;

public class GetAllRestaurantsUseCase
{
    private readonly IUnitOfWork _unitOfWork;

    public GetAllRestaurantsUseCase(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<IEnumerable<RestaurantResponseDto>> ExecuteAsync()
    {
        var restaurants = await _unitOfWork.Restaurants.GetAllAsync();

        return restaurants.Select(r => new RestaurantResponseDto(
            r.Id,
            r.Name,
            r.Description,
            r.Address,
            r.PhoneNumber,
            r.ImageUrl,
            r.OpeningHours,
            r.Rating,
            r.IsActive,
            r.CreatedAt,
            r.UpdatedAt
        ));
    }
}
