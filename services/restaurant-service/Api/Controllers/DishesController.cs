using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantService.Application.DTOs.DishDTOs;
using RestaurantService.Application.UseCases.DishUseCases;

namespace RestaurantService.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class DishesController : ControllerBase
{
    private readonly GetAllDishesUseCase _getAll;
    private readonly GetDishByIdUseCase _getById;
    private readonly CreateDishUseCase _create;
    private readonly UpdateDishUseCase _update;
    private readonly DeleteDishUseCase _delete;

    public DishesController(
        GetAllDishesUseCase getAll,
        GetDishByIdUseCase getById,
        CreateDishUseCase create,
        UpdateDishUseCase update,
        DeleteDishUseCase delete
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
        [FromQuery] int? categoryId = null,
        [FromQuery] int? restaurantId = null
    )
    {
        var dishes = await _getAll.ExecuteAsync(categoryId, restaurantId);
        return Ok(dishes);
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id)
    {
        var dish = await _getById.ExecuteAsync(id);
        if (dish is null)
            return NotFound(new { message = $"Dish with ID {id} not found." });

        return Ok(dish);
    }

    [Authorize(Policy = "admin")]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateDishDto dto)
    {
        try
        {
            var created = await _create.ExecuteAsync(dto);
            return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [Authorize(Policy = "admin")]
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateDishDto dto)
    {
        try
        {
            var updated = await _update.ExecuteAsync(id, dto);
            if (updated is null)
                return NotFound(new { message = $"Dish with ID {id} not found." });

            return Ok(updated);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [Authorize(Policy = "admin")]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var result = await _delete.ExecuteAsync(id);
        if (!result)
            return NotFound(new { message = $"Dish with ID {id} not found." });

        return NoContent();
    }
}
