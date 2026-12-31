namespace PieceOfCake.Contracts.DishFeature;

/// <param name="Reason">Required. The owner can read it.</param>
/// <param name="RequestedAt">From the review of the dish that the reviewer has read. Empty for a dish that is public already.</param>
public record DishRejectDto(string? Reason, DateTimeOffset? RequestedAt);
