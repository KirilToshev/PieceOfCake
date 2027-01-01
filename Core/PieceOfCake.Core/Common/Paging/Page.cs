namespace PieceOfCake.Core.Common.Paging;

/// <param name="End">Where the next page starts. Null when there is none.</param>
public sealed record Page<TEntity> (IReadOnlyCollection<TEntity> Items, PagePosition? End) where TEntity : class;
