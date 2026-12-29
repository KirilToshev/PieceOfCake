using CSharpFunctionalExtensions;
using PieceOfCake.Application.Common.Services;
using PieceOfCake.Contracts.DishFeature;
using PieceOfCake.Application.DishFeature.Dtos.Mapping;
using PieceOfCake.Core.Common.Persistence;
using PieceOfCake.Core.Common.Resources;
using PieceOfCake.Core.DishFeature.Entities;
using PieceOfCake.Core.DishFeature.Specifications;
using PieceOfCake.Core.MenuFeature.Specifications;

namespace PieceOfCake.Application.DishFeature.Services;

public class MealOfTheDayTypeService : 
    BaseService<IMealOfTheDayTypeRepository, MealOfTheDayType>, 
    IMealOfTheDayTypeService
{
    protected override IMealOfTheDayTypeRepository Repository => 
        UnitOfWork.MealOfTheDayTypeRepository;

    public MealOfTheDayTypeService (
        IResources i18n,
        IUnitOfWork unitOfWork)
        : base (i18n, unitOfWork)
    {
    }

    public async Task<IReadOnlyCollection<MealOfTheDayTypeDto>> GetAllAsync (CancellationToken cancellationToken)
    {
        var mealTypes = await Repository.GetAsync(cancellationToken);
        return MapToGetDtos(mealTypes.InOrder());
    }

    private static IReadOnlyCollection<MealOfTheDayTypeDto> MapToGetDtos (IEnumerable<MealOfTheDayType> mealTypes) =>
        mealTypes.Select(x => x.MapToGetDto()).ToArray().AsReadOnly();

    public Task<Result<MealOfTheDayTypeDto>> GetByIdAsync (Guid id, CancellationToken cancellationToken)
    {
        return GetEntityAsync(id, cancellationToken).Map(x => x.MapToGetDto());
    }

    public Task<Result<MealOfTheDayTypeDto>> UpdateAsync (MealOfTheDayTypeUpdateDto mealOfTheDayTypeUpdateDto, CancellationToken cancellationToken)
    {
        return GetEntityAsync(mealOfTheDayTypeUpdateDto.Id, cancellationToken)
            .Bind(mt => mt.UpdateAsync(mealOfTheDayTypeUpdateDto.Name, I18N, UnitOfWork, cancellationToken)
            .Map(async mealOfTheDayType =>
            {
                Repository.Update(mealOfTheDayType);
                await SaveAsync(cancellationToken);
                return mealOfTheDayType.MapToGetDto();
            }));
    }
    public Task<Result<MealOfTheDayTypeDto>> CreateAsync (MealOfTheDayTypeCreateDto mealOfTheDayTypeCreateDto, CancellationToken cancellationToken)
    {
        return MealOfTheDayType.Create(mealOfTheDayTypeCreateDto.Name, I18N, UnitOfWork, cancellationToken)
            .Map(async x =>
            {
                var others = await Repository.GetAsync(cancellationToken);
                MealOfTheDayType.Arrange([.. others.InOrder(), x]);
                Repository.Insert(x);
                await SaveAsync(cancellationToken);
                return x.MapToGetDto();
            });
    }

    public async Task<Result<IReadOnlyCollection<MealOfTheDayTypeDto>>> MoveAsync (Guid id, int position, CancellationToken cancellationToken)
    {
        var mealTypes = (await Repository.GetAsync(cancellationToken)).InOrder().ToList();
        if (mealTypes.Find(x => x.Id == id) is not { } moved)
            return NotFound(id).ConvertFailure<IReadOnlyCollection<MealOfTheDayTypeDto>>();

        mealTypes.Remove(moved);
        mealTypes.Insert(Math.Clamp(position - 1, 0, mealTypes.Count), moved);
        MealOfTheDayType.Arrange(mealTypes);
        mealTypes.ForEach(Repository.Update);
        await SaveAsync(cancellationToken);
        return Result.Success(MapToGetDtos(mealTypes));
    }

    public Task<Result> DeleteAsync (Guid id, CancellationToken cancellationToken)
    {
        return GetEntityAsync(id, cancellationToken)
            .Bind(async mu =>
            {
                var dishes = await UnitOfWork.DishRepository
                    .CountAsync(new DishForMealOfTheDayTypesSpecification([id]), cancellationToken);
                var menus = await UnitOfWork.MenuRepository
                    .CountAsync(new MenuWithMealOfTheDayTypeSpecification(id), cancellationToken);
                var notInUse = CheckNotInUse(x => x.CommonTerms.MealOfTheDayType, dishes, menus);
                if (notInUse.IsFailure)
                    return notInUse;

                Repository.Delete(mu);
                await UnitOfWork.SaveAsync(cancellationToken);
                return Result.Success();
            });
    }
}
