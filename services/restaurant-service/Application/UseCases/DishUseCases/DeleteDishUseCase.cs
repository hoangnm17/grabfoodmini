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
        var dish = await _unitOfWork.Dishes.GetByIdAsync(id);
        if (dish is null)
            return false;

        // Keep the stock row available for pending Saga compensation and historical snapshots.
        dish.IsAvailable = false;
        _unitOfWork.Dishes.Update(dish);
        await _unitOfWork.SaveChangesAsync();

        return true;
    }
}
