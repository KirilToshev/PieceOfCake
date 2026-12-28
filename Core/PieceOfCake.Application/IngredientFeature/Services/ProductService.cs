using CSharpFunctionalExtensions;
using PieceOfCake.Application.Common.Services;
using PieceOfCake.Contracts.IngredientFeature;
using PieceOfCake.Application.IngredientFeature.Dtos.Mapping;
using PieceOfCake.Core.Common.Persistence;
using PieceOfCake.Core.Common.Resources;
using PieceOfCake.Core.DishFeature.Specifications;
using PieceOfCake.Core.IngredientFeature.Entities;
using PieceOfCake.Core.IngredientFeature.Specifications;

namespace PieceOfCake.Application.IngredientFeature.Services;

public class ProductService : BaseService<IProductRepository, Product>, IProductService
{
    private const int MaxSearchResults = 10;

    protected override IProductRepository Repository => UnitOfWork.ProductRepository;

    public ProductService (
        IResources resources,
        IUnitOfWork unitOfWork)
        : base (resources, unitOfWork)
    {
    }

    public async Task<IReadOnlyCollection<ProductGetDto>> GetAllAsync (CancellationToken cancellationToken)
    {
        var products = await Repository.GetAsync(cancellationToken);
        return products.Select(p => p.MapToGetDto()).ToArray().AsReadOnly();
    }

    public async Task<IReadOnlyCollection<ProductGetDto>> SearchAsync (string? text, CancellationToken cancellationToken)
    {
        text = text?.Trim();
        if (string.IsNullOrEmpty(text))
            return [];

        var products = await Repository.GetAsync(new ProductWithTextInNameSpecification(text), cancellationToken);
        return products.Select(p => p.MapToGetDto())
            .OrderByDescending(p => p.Name.Equals(text, StringComparison.CurrentCultureIgnoreCase))
            .ThenByDescending(p => p.Name.StartsWith(text, StringComparison.CurrentCultureIgnoreCase))
            .ThenBy(p => p.Name, StringComparer.CurrentCulture)
            .Take(MaxSearchResults)
            .ToArray().AsReadOnly();
    }

    public Task<Result<ProductGetDto>> GetByIdAsync (Guid id, CancellationToken cancellationToken)
    {
        return GetEntityAsync(id, cancellationToken).Map(x => x.MapToGetDto());
    }

    public async Task<Result<ProductGetDto>> UpdateAsync (ProductUpdateDto updateDto, CancellationToken cancellationToken)
    {
        return await GetEntityAsync(updateDto.Id, cancellationToken)
            .Bind(product => product.UpdateAsync(updateDto.Name, I18N, UnitOfWork, cancellationToken)
            .Map(async product =>
            {
                Repository.Update(product);
                await SaveAsync(cancellationToken);
                return product.MapToGetDto();
            }));
    }

    public Task<Result<ProductGetDto>> CreateAsync (ProductCreateDto createDto, CancellationToken cancellationToken)
    {
        return Product.CreateAsync(createDto.Name, I18N, UnitOfWork, cancellationToken)
            .Map(async product =>
            {
                Repository.Insert(product);
                await SaveAsync(cancellationToken);
                return product.MapToGetDto();
            });
    }

    public async Task<Result> DeleteAsync (Guid id, CancellationToken cancellationToken)
    {
        return await GetEntityAsync(id, cancellationToken)
            .Bind(async product =>
            {
                var dishes = await UnitOfWork.DishRepository
                    .CountAsync(new DishWithProductSpecification(product.Id), cancellationToken);
                var notInUse = CheckNotInUse(x => x.CommonTerms.Product, dishes: dishes);
                if (notInUse.IsFailure)
                    return notInUse;

                Repository.Delete(product);
                await SaveAsync(cancellationToken);
                return Result.Success();
            });
    }
}
