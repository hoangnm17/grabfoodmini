using GrabFood.Messaging;
using RestaurantService.Application.Reservations;
using RestaurantService.Application.UseCases.CategoryUseCases;
using RestaurantService.Application.UseCases.DishUseCases;
using RestaurantService.Application.UseCases.MenuUseCases;
using RestaurantService.Application.UseCases.RestaurantUseCases;
using RestaurantService.Domain.Interfaces;
using RestaurantService.Infrastructure.Persistence;
using RestaurantService.Infrastructure.Repositories;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceInfrastructure<AppDbContext, ReservationUseCases>("restaurant-service");
builder.Services.AddScoped<IReservationRepository, ReservationRepository>();
builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();

// Restaurant Use Cases
builder.Services.AddScoped<GetAllRestaurantsUseCase>();
builder.Services.AddScoped<GetRestaurantByIdUseCase>();
builder.Services.AddScoped<CreateRestaurantUseCase>();
builder.Services.AddScoped<UpdateRestaurantUseCase>();
builder.Services.AddScoped<DeleteRestaurantUseCase>();

// Menu Use Cases
builder.Services.AddScoped<GetAllMenusUseCase>();
builder.Services.AddScoped<GetMenuByIdUseCase>();
builder.Services.AddScoped<GetFullMenuByRestaurantUseCase>();
builder.Services.AddScoped<CreateMenuUseCase>();
builder.Services.AddScoped<UpdateMenuUseCase>();
builder.Services.AddScoped<DeleteMenuUseCase>();

// Category Use Cases
builder.Services.AddScoped<GetAllCategoriesUseCase>();
builder.Services.AddScoped<GetCategoryByIdUseCase>();
builder.Services.AddScoped<CreateCategoryUseCase>();
builder.Services.AddScoped<UpdateCategoryUseCase>();
builder.Services.AddScoped<DeleteCategoryUseCase>();

// Dish Use Cases
builder.Services.AddScoped<GetAllDishesUseCase>();
builder.Services.AddScoped<GetDishByIdUseCase>();
builder.Services.AddScoped<CreateDishUseCase>();
builder.Services.AddScoped<UpdateDishUseCase>();
builder.Services.AddScoped<DeleteDishUseCase>();

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
var app = builder.Build();
await app.Initialize<AppDbContext>();
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
app.MapControllers();
app.MapGet("/health", () => Results.Redirect("/health/ready"));
app.Run();
