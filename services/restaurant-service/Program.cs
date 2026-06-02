using Microsoft.EntityFrameworkCore;
using RestaurantService.Application.UseCases.CategoryUseCases;
using RestaurantService.Application.UseCases.DishUseCases;
using RestaurantService.Domain.Interfaces;
using RestaurantService.Infrastructure.Persistence;
using RestaurantService.Infrastructure.Repositories;
using RestaurantService.Interfaces.Middlewares;

var builder = WebApplication.CreateBuilder(args);

// ─── Database ─────────────────────────────────────────────────────────────────
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' is not configured.");

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(connectionString, sqlOptions =>
    {
        sqlOptions.EnableRetryOnFailure(
            maxRetryCount: 5,
            maxRetryDelay: TimeSpan.FromSeconds(30),
            errorNumbersToAdd: null);
    }));

// ─── Dependency Injection ──────────────────────────────────────────────────────
builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();

builder.Services.AddScoped<GetAllCategoriesUseCase>();
builder.Services.AddScoped<GetCategoryByIdUseCase>();
builder.Services.AddScoped<CreateCategoryUseCase>();
builder.Services.AddScoped<UpdateCategoryUseCase>();
builder.Services.AddScoped<DeleteCategoryUseCase>();

builder.Services.AddScoped<GetAllDishesUseCase>();
builder.Services.AddScoped<GetDishByIdUseCase>();
builder.Services.AddScoped<CreateDishUseCase>();
builder.Services.AddScoped<UpdateDishUseCase>();
builder.Services.AddScoped<DeleteDishUseCase>();

// ─── Controllers & API ───────────────────────────────────────────────────────
builder.Services.AddControllers();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new()
    {
        Title = "Restaurant Service API",
        Version = "v1",
        Description = "Microservice for managing restaurant menu, dishes, and categories"
    });
});

// ─── CORS ─────────────────────────────────────────────────────────────────────
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

var app = builder.Build();

// ─── Auto Migration on Startup ─────────────────────────────────────────────────
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.Migrate();
}

// ─── Middleware Pipeline ───────────────────────────────────────────────────────
app.UseMiddleware<ErrorHandlerMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c => c.SwaggerEndpoint("/swagger/v1/swagger.json", "Restaurant Service v1"));
}

app.UseCors("AllowAll");

app.UseAuthorization();

app.MapControllers();

// ─── Health Check ─────────────────────────────────────────────────────────────
app.MapGet("/health", () => Results.Ok(new { status = "healthy", service = "restaurant-service", timestamp = DateTime.UtcNow }));

app.Run();
