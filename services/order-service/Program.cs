using GrabFood.Messaging;
using OrderService.Api;
using OrderService.Application;
using OrderService.Infrastructure;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceInfrastructure<OrderDb, OrderEvents>("order-service");
builder.Services.AddScoped<IOrderRepository, OrderRepository>();
builder.Services.AddScoped<OrderUseCases>();
builder.Services.AddHostedService<DeadlineWorker>();
var app = builder.Build();
await app.Initialize<OrderDb>();
app.MapOrders();
app.Run();
