namespace PieceOfCake.Contracts.DishFeature;

/// <param name="RequestedAt">
/// From the review of the dish that the reviewer has read. So nobody approves a dish that its owner changed in the meantime.
/// </param>
public record DishApproveDto(DateTimeOffset? RequestedAt);
