using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantService.Application.DTOs.CategoryDTOs;
using RestaurantService.Application.UseCases.CategoryUseCases;

namespace RestaurantService.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class CategoriesController : ControllerBase
{
    private readonly GetAllCategoriesUseCase _getAll;
    private readonly GetCategoryByIdUseCase _getById;
    private readonly CreateCategoryUseCase _create;
    private readonly UpdateCategoryUseCase _update;
    private readonly DeleteCategoryUseCase _delete;

    public CategoriesController(
        GetAllCategoriesUseCase getAll,
        GetCategoryByIdUseCase getById,
        CreateCategoryUseCase create,
        UpdateCategoryUseCase update,
        DeleteCategoryUseCase delete
    )
    {
        _getAll = getAll;
        _getById = getById;
        _create = create;
        _update = update;
        _delete = delete;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] int? menuId = null,
        [FromQuery] int? restaurantId = null
    )
    {
        var categories = await _getAll.ExecuteAsync(menuId, restaurantId);
        return Ok(categories);
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id)
    {
        var category = await _getById.ExecuteAsync(id);
        if (category is null)
            return NotFound(new { message = $"Category with ID {id} not found." });

        return Ok(category);
    }

    [Authorize(Policy = "admin")]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateCategoryDto dto)
    {
        var created = await _create.ExecuteAsync(dto);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [Authorize(Policy = "admin")]
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateCategoryDto dto)
    {
        var updated = await _update.ExecuteAsync(id, dto);
        if (updated is null)
            return NotFound(new { message = $"Category with ID {id} not found." });

        return Ok(updated);
    }

    [Authorize(Policy = "admin")]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var result = await _delete.ExecuteAsync(id);
        if (!result)
            return NotFound(new { message = $"Category with ID {id} not found." });

        return NoContent();
    }
}
