using CSharpFunctionalExtensions;
using PieceOfCake.Application.Common;
using PieceOfCake.Application.Common.Services;
using PieceOfCake.Contracts.Common;
using PieceOfCake.Contracts.IngredientFeature;
using PieceOfCake.Application.IngredientFeature.Dtos.Mapping;
using PieceOfCake.Core.Common.Persistence;
using PieceOfCake.Core.Common.Resources;
using PieceOfCake.Core.DishFeature.Specifications;
using PieceOfCake.Core.IngredientFeature.Entities;

namespace PieceOfCake.Application.IngredientFeature.Services;

public class MeasureUnitService : BaseService<IMeasureUnitRepository, MeasureUnit>, IMeasureUnitService
{
    protected override IMeasureUnitRepository Repository => UnitOfWork.MeasureUnitRepository;

    public MeasureUnitService (
        IResources resources,
        IUnitOfWork unitOfWork)
        : base(resources, unitOfWork)
    {
    }

    public async Task<IReadOnlyCollection<MeasureUnitGetDto>> GetAllAsync (CancellationToken cancellationToken)
    {
        var mesureUnits = await Repository.GetAsync(cancellationToken);
        return mesureUnits.Select(x => x.MapToGetDto()).ToArray().AsReadOnly();
    }

    public Task<Result<PageDto<MeasureUnitGetDto>>> GetPageAsync (PageQueryDto query, CancellationToken cancellationToken)
    {
        return query.ToPageRequest<MeasureUnit>(I18N)
            .Map(request => Repository.GetPageAsync(request, cancellationToken))
            .Map(page => page.ToPageDto(page.Items.Select(x => x.MapToGetDto()).ToArray().AsReadOnly()));
    }

    public Task<Result<MeasureUnitGetDto>> GetByIdAsync (Guid id, CancellationToken cancellationToken)
    {
        return GetEntityAsync(id, cancellationToken).Map(x => x.MapToGetDto());
    }

    public Task<Result<MeasureUnitGetDto>> UpdateAsync (MeasureUnitUpdateDto updateDto, CancellationToken cancellationToken)
    {
        return GetEntityAsync(updateDto.Id, cancellationToken)
            .Bind(measureUnit =>  measureUnit.UpdateAsync(updateDto.Name, I18N, UnitOfWork, cancellationToken)
            .Map(async measureUnit =>
            {
                Repository.Update(measureUnit);
                await SaveAsync(cancellationToken);
                return measureUnit.MapToGetDto();
            }));
    }

    public Task<Result<MeasureUnitGetDto>> CreateAsync (MeasureUnitCreateDto createDto, CancellationToken cancellationToken)
    {
        return MeasureUnit.CreateAsync(createDto.Name, I18N, UnitOfWork, cancellationToken)
            .Map(async x =>
            {
                Repository.Insert(x);
                await SaveAsync(cancellationToken);
                return x.MapToGetDto();
            });
    }

    public Task<Result> DeleteAsync (Guid id, CancellationToken cancellationToken)
    {
        return GetEntityAsync(id, cancellationToken)
            .Bind(async mu =>
            {
                var dishes = await UnitOfWork.DishRepository
                    .CountAsync(new DishWithMeasureUnitSpecification(mu.Id), cancellationToken);
                var notInUse = CheckNotInUse(x => x.CommonTerms.MeasureUnit, dishes: dishes);
                if (notInUse.IsFailure)
                    return notInUse;

                Repository.Delete(mu);
                await SaveAsync(cancellationToken);
                return Result.Success();
            });
    }
}
