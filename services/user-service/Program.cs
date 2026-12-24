using GrabFood.Messaging;
using UserService.Api;
using UserService.Application;
using UserService.Infrastructure;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceInfrastructure<UserDb, ProfileUseCases>("user-service");
builder.Services.AddScoped<IProfileRepository, ProfileRepository>();
builder.Services.AddScoped<ProfileUseCases>();
var app = builder.Build();
await app.Initialize<UserDb>();
app.MapProfiles();
app.Run();
