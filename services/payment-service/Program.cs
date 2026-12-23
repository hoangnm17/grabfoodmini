using GrabFood.Messaging;
using PaymentService.Api;
using PaymentService.Application;
using PaymentService.Infrastructure;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceInfrastructure<PaymentDb, PaymentUseCases>("payment-service");
builder.Services.AddScoped<IPaymentRepository, PaymentRepository>();
builder.Services.AddScoped<PaymentUseCases>();
builder.Services.AddSingleton<IPaymentProvider, MockPaymentProvider>();
builder.Services.AddHostedService<PaymentWorker>();
var app = builder.Build();
await app.Initialize<PaymentDb>();
app.MapPayments();
app.Run();
