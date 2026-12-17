using System.Text.Json.Serialization;
using KRT.Onboarding.Infrastructure;
using KRT.Onboarding.Service;
using KRT.Onboarding.Web.Extensions;
using KRT.Onboarding.Web.Middlewares;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddControllers()
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.AddProblemDetails();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddApiRateLimiting(builder.Configuration);

builder.Services
    .AddServices(builder.Configuration)
    .AddInfrastructure(builder.Configuration);

var app = builder.Build();

app.UseMiddleware<ExceptionHandlingMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseRateLimiter();
app.MapControllers();

await app.Services.ApplyDatabaseMigrationsAsync();
await app.RunAsync();
