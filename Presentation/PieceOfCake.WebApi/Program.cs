using PieceOfCake.Application.DishFeature.Services;
using PieceOfCake.Application.IngredientFeature.Services;
using PieceOfCake.Application.MenuFeature.Services;
using PieceOfCake.Core.Common.Resources;
using PieceOfCake.DAL;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
var sqlConnectionString =
    builder.Configuration.GetConnectionString("SqlDatabase")
        ?? throw new InvalidOperationException("Connection string 'SqlDatabase' not found.");

builder.Services.AddLocalization();
builder.Services.AddSingleton<IResources, Resources>();
builder.Services.AddDataAccess(sqlConnectionString);

builder.Services.AddScoped<IProductService, ProductService>();
builder.Services.AddScoped<IMeasureUnitService, MeasureUnitService>();
builder.Services.AddScoped<IMealOfTheDayTypeService, MealOfTheDayTypeService>();
builder.Services.AddScoped<IDishService, DishService>();
builder.Services.AddScoped<IMenuService, MenuService>();

builder.Services
    // Empty texts are left to the entities, whose messages are translated.
    .AddControllers(options => options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true)
    .AddJsonOptions(options => options.JsonSerializerOptions.RespectNullableAnnotations = true);
builder.Services.AddProblemDetails();
builder.Services.AddHealthChecks();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

var app = builder.Build();

// Configure the HTTP request pipeline.
if(app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}
else
{
    app.UseExceptionHandler();
}

app.UseHttpsRedirection();

// Picks the language of the error messages from the Accept-Language header.
string[] cultures = ["en-US", "bg-BG"];
app.UseRequestLocalization(options => options
    .SetDefaultCulture(cultures[0])
    .AddSupportedCultures(cultures)
    .AddSupportedUICultures(cultures));

app.UseAuthorization();

app.MapControllers();
// Must not query the database: that would wake it up and use up the free quota.
app.MapHealthChecks("/healthz");

app.Run();
