using PieceOfCake.Application.AccountFeature.Services;
using PieceOfCake.Application.DishFeature.Services;
using PieceOfCake.Application.IngredientFeature.Services;
using PieceOfCake.Application.MenuFeature.Services;
using PieceOfCake.Contracts.Common;
using PieceOfCake.Core.Common.Resources;
using PieceOfCake.DAL;
using PieceOfCake.WebApi.Accounts;
using PieceOfCake.WebApi.Emails;
using PieceOfCake.WebApi.Pictures;
using PieceOfCake.WebApi.RateLimiting;
using PieceOfCake.WebApi.WebApp;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
var sqlConnectionString =
    builder.Configuration.GetConnectionString("SqlDatabase")
        ?? throw new InvalidOperationException("Connection string 'SqlDatabase' not found.");

builder.Services.AddLocalization();
builder.Services.AddSingleton<IResources, Resources>();
builder.Services.AddDataAccess(sqlConnectionString);
// Before AddAccounts, which removes a service that Blazor also adds. That one would use the database while the app starts.
builder.Services.AddRazorComponents().AddInteractiveWebAssemblyComponents();
builder.Services.AddAccounts();
builder.Services.AddEmails(builder.Configuration);
builder.Services.AddRateLimits();

builder.Services.AddScoped<IProductService, ProductService>();
builder.Services.AddScoped<IMeasureUnitService, MeasureUnitService>();
builder.Services.AddScoped<IMealOfTheDayTypeService, MealOfTheDayTypeService>();
builder.Services.AddScoped<IDishService, DishService>();
builder.Services.AddScoped<IDishPictureService, DishPictureService>();
builder.Services.AddSingleton<IPictureShrinker, PictureShrinker>();
builder.Services.AddScoped<IMenuService, MenuService>();
builder.Services.AddScoped<IInvitationService, InvitationService>();
builder.Services.AddScoped<IAccountService, AccountService>();

builder.Services
    // Empty texts are left to the entities, whose messages are translated.
    .AddControllers(options => options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true)
    .AddJsonOptions(options => options.JsonSerializerOptions.RespectNullableAnnotations = true);
builder.Services.AddProblemDetails();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi(options => options.AddLogin());
builder.Services.AddHealthChecks();

var app = builder.Build();

// Configure the HTTP request pipeline.
if(!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler();
}

app.UseHttpsRedirection();

// Picks the language of the error messages, the emails and the web app: the one in the cookie, which the web app sets
// for users who chose a language, or else one from the Accept-Language header.
// Browsers send a language with or without a country. .NET uses "bg" for "bg-BG", but not the other way around.
// Without "en", someone who asks for British English first and Bulgarian second would get Bulgarian.
string[] cultures = ["en-US", Languages.English, "bg-BG", Languages.Bulgarian];
app.UseRequestLocalization(options => options
    .SetDefaultCulture(cultures[0])
    .AddSupportedCultures(cultures)
    .AddSupportedUICultures(cultures));

// The page at /swagger, which reads the document from MapOpenApi.
app.UseSwaggerUI(options => options.SwaggerEndpoint("/openapi/v1.json", "PieceOfCake"));

app.UseAuthentication();
app.UseAuthorization();
// After signing in, because some limits are per user.
app.UseRateLimiter();

app.MapControllers();
app.MapWebApp();
// Open, because Swagger needs it before anyone can sign in there.
app.MapOpenApi().AllowAnonymous();
// Tells Azure that the app is up. Azure can't sign in, and would restart the app if this were locked.
// It doesn't check the database, because that would keep the free one awake.
app.MapHealthChecks("/health").AllowAnonymous();

app.Run();
