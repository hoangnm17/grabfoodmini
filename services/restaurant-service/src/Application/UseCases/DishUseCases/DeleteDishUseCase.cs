using RestaurantService.Domain.Interfaces;

namespace RestaurantService.Application.UseCases.DishUseCases;

public class DeleteDishUseCase
{
    private readonly IUnitOfWork _unitOfWork;

    public DeleteDishUseCase(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<bool> ExecuteAsync(int id)
    {
        var exists = await _unitOfWork.Dishes.ExistsAsync(id);
        if (!exists) return false;

        return await _unitOfWork.Dishes.DeleteAsync(id);
    }
}
