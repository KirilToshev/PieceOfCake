using CSharpFunctionalExtensions;
using PieceOfCake.Application.Common;
using PieceOfCake.Application.Common.Services;
using PieceOfCake.Contracts.AccountFeature;
using PieceOfCake.Contracts.Common;
using PieceOfCake.Contracts.IngredientFeature;
using PieceOfCake.Application.IngredientFeature.Dtos.Mapping;
using PieceOfCake.Core.Common.Enumerations;
using PieceOfCake.Core.Common.Persistence;
using PieceOfCake.Core.Common.Resources;
using PieceOfCake.Core.Common.Specifications;
using PieceOfCake.Core.DishFeature.Specifications;
using PieceOfCake.Core.IngredientFeature.Entities;
using PieceOfCake.Core.IngredientFeature.Specifications;

namespace PieceOfCake.Application.IngredientFeature.Services;

public class ProductService : BaseService<IProductRepository, Product>, IProductService
{
    private readonly ICurrentUser _currentUser;

    protected override IProductRepository Repository => UnitOfWork.ProductRepository;

    public ProductService (
        IResources resources,
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser)
        : base (resources, unitOfWork)
    {
        _currentUser = currentUser;
    }

    /// <summary>
    /// A private product of someone else looks like it doesn't exist, except to the people who look after the library.
    /// </summary>
    protected override async Task<Result<Product>> GetEntityAsync (Guid id, CancellationToken cancellationToken) =>
        await base.GetEntityAsync(id, cancellationToken)
            .Bind(product => _currentUser.CanSee(product) ? product : NotFound(id));

    /// <summary>
    /// The public products, the user's own private ones, and those of everyone for the people who look after the library.
    /// </summary>
    public async Task<IReadOnlyCollection<ProductGetDto>> GetAllAsync (CancellationToken cancellationToken)
    {
        var products = _currentUser.CanSeePrivateProducts
            ? await Repository.GetAsync(cancellationToken)
            : await Repository.GetAsync(
                new ProductIsPublicSpecification().Or(new ProductOwnedBySpecification(_currentUser.Id)), cancellationToken);
        return await MapToGetDtosAsync(products, cancellationToken);
    }

    public Task<Result<PageDto<ProductGetDto>>> GetPageAsync (PageQueryDto query, bool isPrivate, CancellationToken cancellationToken)
    {
        var own = new ProductOwnedBySpecification(_currentUser.Id);
        Specification<Product> filter = new ProductIsPublicSpecification();
        if (isPrivate)
        {
            filter = new ProductIsPrivateSpecification();
            if (!_currentUser.CanSeePrivateProducts)
                filter = filter.And(own);
        }

        return query.ToPageRequest<Product>(I18N)
            .Map(request => Repository.GetPageAsync(
                request with { Filter = filter, First = isPrivate ? own : null }, cancellationToken))
            .Map(async page => page.ToPageDto(await MapToGetDtosAsync(page.Items, cancellationToken)));
    }

    public async Task<Result<IReadOnlyCollection<IdNameDto<Guid>>>> SearchAsync (string? text, Guid? dishId, CancellationToken cancellationToken)
    {
        var forDish = new ProductForDishSpecification(_currentUser.Id);
        if (dishId is { } id)
        {
            var dish = await UnitOfWork.DishRepository.GetByIdAsync(id, cancellationToken);
            if (dish is null || !_currentUser.CanChange(dish))
                return NotFound(id).ConvertFailure<IReadOnlyCollection<IdNameDto<Guid>>>();
            forDish = new ProductForDishSpecification(dish);
        }

        text = text?.Trim();
        if (string.IsNullOrEmpty(text))
            return Result.Success<IReadOnlyCollection<IdNameDto<Guid>>>([]);

        var products = await Repository.GetAsync(new WithTextInNameSpecification<Product>(text).And(forDish), cancellationToken);
        return Result.Success(products.Select(x => x.MapToIdNameDto()).BestMatches(text));
    }

    public Task<Result<ProductGetDto>> GetByIdAsync (Guid id, CancellationToken cancellationToken)
    {
        return GetEntityAsync(id, cancellationToken).Map(product => MapToGetDtoAsync(product, cancellationToken));
    }

    public async Task<Result<ProductGetDto>> UpdateAsync (ProductUpdateDto updateDto, CancellationToken cancellationToken)
    {
        return await GetEntityAsync(updateDto.Id, cancellationToken)
            .Bind(CheckCanChange)
            .Bind(product => product.UpdateAsync(updateDto.Name, I18N, UnitOfWork, cancellationToken)
            .Map(async product =>
            {
                Repository.Update(product);
                await SaveAsync(cancellationToken);
                return await MapToGetDtoAsync(product, cancellationToken);
            }));
    }

    /// <summary>
    /// Editors manage the public products, so theirs are public at once.
    /// </summary>
    public Task<Result<ProductGetDto>> CreateAsync (ProductCreateDto createDto, CancellationToken cancellationToken)
    {
        var visibility = _currentUser.IsAdmin || _currentUser.CanEdit ? Visibility.Public : Visibility.Private;
        return Product.CreateAsync(_currentUser.Id, createDto.Name, visibility, I18N, UnitOfWork, cancellationToken)
            .Map(async product =>
            {
                Repository.Insert(product);
                await SaveAsync(cancellationToken);
                return await MapToGetDtoAsync(product, cancellationToken);
            });
    }

    public async Task<Result> DeleteAsync (Guid id, CancellationToken cancellationToken)
    {
        return await GetEntityAsync(id, cancellationToken)
            .Bind(CheckCanChange)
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

    private Result<Product> CheckCanChange (Product product) =>
        _currentUser.CanChange(product)
            ? product
            : Result.Failure<Product>(product.Visibility == Visibility.Public
                ? I18N.UserErrors.OnlyEditorCanChange
                : I18N.GenereteSentence(x => x.UserErrors.OnlyOwnerOrEditorCanChange, x => x.CommonTerms.Product));

    private async Task<ProductGetDto> MapToGetDtoAsync (Product product, CancellationToken cancellationToken) =>
        (await MapToGetDtosAsync([product], cancellationToken)).Single();

    private async Task<IReadOnlyCollection<ProductGetDto>> MapToGetDtosAsync (IReadOnlyCollection<Product> products, CancellationToken cancellationToken)
    {
        var ownerIds = products.Where(x => x.Visibility == Visibility.Private).Select(x => x.OwnerId).OfType<Guid>().Distinct().ToList();
        var names = ownerIds.Count > 0
            ? await UnitOfWork.UserRepository.GetNamesAsync(ownerIds, cancellationToken)
            : new Dictionary<Guid, string>();

        return products.Select(product => product.MapToGetDto(
                product.OwnerId is { } id && names.TryGetValue(id, out var name) ? new UserNameDto(id, name) : null,
                _currentUser.CanChange(product)))
            .ToArray().AsReadOnly();
    }
}
