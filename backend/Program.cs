using ExamSphere.Api.Middleware;
using ExamSphere.Api.Services;
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);

// 1. Register controllers and API explorer for Swagger.
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "ExamSphere API",
        Version = "v1",
        Description = "Backend API for the ExamSphere Online Examination & Monitoring System."
    });
});

// 2. Register application services for Dependency Injection.
builder.Services.AddScoped<IHealthService, HealthService>();

// 3. Read allowed CORS origins from environment-based configuration (appsettings.*.json / env vars).
var allowedOrigins = builder.Configuration
    .GetSection("Cors:AllowedOrigins")
    .Get<string[]>() ?? Array.Empty<string>();

builder.Services.AddCors(options =>
{
    options.AddPolicy("FrontendCors", policy =>
    {
        if (allowedOrigins.Length > 0)
        {
            policy.WithOrigins(allowedOrigins)
                  .AllowAnyHeader()
                  .AllowAnyMethod();
        }
    });
});

var app = builder.Build();

// 4. Catch unhandled exceptions early in the request pipeline.
app.UseMiddleware<GlobalExceptionMiddleware>();

// 5. Enable Swagger UI in development.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.UseCors("FrontendCors");

app.UseAuthorization();

app.MapControllers();

app.Run();
