using RestaurantService.Domain.Interfaces;

namespace RestaurantService.Application.UseCases.MenuUseCases;

public class DeleteMenuUseCase
{
    private readonly IUnitOfWork _unitOfWork;

    public DeleteMenuUseCase(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<bool> ExecuteAsync(int id)
    {
        var menu = await _unitOfWork.Menus.GetByIdAsync(id);
        if (menu is null)
            return false;

        _unitOfWork.Menus.Delete(menu);
        await _unitOfWork.SaveChangesAsync();
        return true;
    }
}
