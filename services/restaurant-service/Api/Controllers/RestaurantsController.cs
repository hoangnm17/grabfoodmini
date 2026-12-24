using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantService.Application.DTOs.RestaurantDTOs;
using RestaurantService.Application.UseCases.RestaurantUseCases;

namespace RestaurantService.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class RestaurantsController : ControllerBase
{
    private readonly GetAllRestaurantsUseCase _getAll;
    private readonly GetRestaurantByIdUseCase _getById;
    private readonly CreateRestaurantUseCase _create;
    private readonly UpdateRestaurantUseCase _update;
    private readonly DeleteRestaurantUseCase _delete;

    public RestaurantsController(
        GetAllRestaurantsUseCase getAll,
        GetRestaurantByIdUseCase getById,
        CreateRestaurantUseCase create,
        UpdateRestaurantUseCase update,
        DeleteRestaurantUseCase delete
    )
    {
        _getAll = getAll;
        _getById = getById;
        _create = create;
        _update = update;
        _delete = delete;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var result = await _getAll.ExecuteAsync();
        return Ok(result);
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id)
    {
        var result = await _getById.ExecuteAsync(id);
        if (result is null)
            return NotFound(new { message = $"Restaurant with ID {id} not found." });

        return Ok(result);
    }

    [Authorize(Policy = "admin")]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateRestaurantDto dto)
    {
        var created = await _create.ExecuteAsync(dto);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [Authorize(Policy = "admin")]
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateRestaurantDto dto)
    {
        var updated = await _update.ExecuteAsync(id, dto);
        if (updated is null)
            return NotFound(new { message = $"Restaurant with ID {id} not found." });

        return Ok(updated);
    }

    [Authorize(Policy = "admin")]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var success = await _delete.ExecuteAsync(id);
        if (!success)
            return NotFound(new { message = $"Restaurant with ID {id} not found." });

        return NoContent();
    }
}
