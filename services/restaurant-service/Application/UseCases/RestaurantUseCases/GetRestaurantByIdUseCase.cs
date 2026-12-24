using RestaurantService.Application.DTOs.RestaurantDTOs;
using RestaurantService.Domain.Interfaces;

namespace RestaurantService.Application.UseCases.RestaurantUseCases;

public class GetRestaurantByIdUseCase
{
    private readonly IUnitOfWork _unitOfWork;

    public GetRestaurantByIdUseCase(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<RestaurantResponseDto?> ExecuteAsync(int id)
    {
        var r = await _unitOfWork.Restaurants.GetByIdAsync(id);
        if (r is null)
            return null;

        return new RestaurantResponseDto(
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
        );
    }
}
