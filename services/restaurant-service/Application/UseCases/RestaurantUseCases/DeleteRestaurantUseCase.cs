using RestaurantService.Domain.Interfaces;

namespace RestaurantService.Application.UseCases.RestaurantUseCases;

public class DeleteRestaurantUseCase
{
    private readonly IUnitOfWork _unitOfWork;

    public DeleteRestaurantUseCase(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<bool> ExecuteAsync(int id)
    {
        var restaurant = await _unitOfWork.Restaurants.GetByIdAsync(id);
        if (restaurant is null)
            return false;

        _unitOfWork.Restaurants.Delete(restaurant);
        await _unitOfWork.SaveChangesAsync();
        return true;
    }
}
