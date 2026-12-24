using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantService.Application.DTOs.MenuDTOs;
using RestaurantService.Application.UseCases.MenuUseCases;

namespace RestaurantService.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class MenusController : ControllerBase
{
    private readonly GetAllMenusUseCase _getAll;
    private readonly GetMenuByIdUseCase _getById;
    private readonly GetFullMenuByRestaurantUseCase _getFullMenu;
    private readonly CreateMenuUseCase _create;
    private readonly UpdateMenuUseCase _update;
    private readonly DeleteMenuUseCase _delete;

    public MenusController(
        GetAllMenusUseCase getAll,
        GetMenuByIdUseCase getById,
        GetFullMenuByRestaurantUseCase getFullMenu,
        CreateMenuUseCase create,
        UpdateMenuUseCase update,
        DeleteMenuUseCase delete
    )
    {
        _getAll = getAll;
        _getById = getById;
        _getFullMenu = getFullMenu;
        _create = create;
        _update = update;
        _delete = delete;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] int? restaurantId = null)
    {
        var result = await _getAll.ExecuteAsync(restaurantId);
        return Ok(result);
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id)
    {
        var result = await _getById.ExecuteAsync(id);
        if (result is null)
            return NotFound(new { message = $"Menu with ID {id} not found." });

        return Ok(result);
    }

    [HttpGet("{id:int}/full")]
    public async Task<IActionResult> GetFullMenu(int id)
    {
        var result = await _getFullMenu.ExecuteAsync(id);
        if (result is null)
            return NotFound(new { message = $"Menu with ID {id} not found." });

        return Ok(result);
    }

    [Authorize(Policy = "admin")]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateMenuDto dto)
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
    public async Task<IActionResult> Update(int id, [FromBody] UpdateMenuDto dto)
    {
        var updated = await _update.ExecuteAsync(id, dto);
        if (updated is null)
            return NotFound(new { message = $"Menu with ID {id} not found." });

        return Ok(updated);
    }

    [Authorize(Policy = "admin")]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var success = await _delete.ExecuteAsync(id);
        if (!success)
            return NotFound(new { message = $"Menu with ID {id} not found." });

        return NoContent();
    }
}
