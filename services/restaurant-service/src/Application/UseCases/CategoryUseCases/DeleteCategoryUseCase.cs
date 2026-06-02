using RestaurantService.Domain.Interfaces;

namespace RestaurantService.Application.UseCases.CategoryUseCases;

public class DeleteCategoryUseCase
{
    private readonly IUnitOfWork _unitOfWork;

    public DeleteCategoryUseCase(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<bool> ExecuteAsync(int id)
    {
        var exists = await _unitOfWork.Categories.ExistsAsync(id);
        if (!exists) return false;

        return await _unitOfWork.Categories.DeleteAsync(id);
    }
}
