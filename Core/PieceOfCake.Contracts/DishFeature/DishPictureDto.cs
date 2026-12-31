using PieceOfCake.Contracts.Common;

namespace PieceOfCake.Contracts.DishFeature;

/// <summary>
/// An uploaded picture. Send its id with a dish to put it there. Otherwise it is deleted after a day.
/// </summary>
public record DishPictureDto : IdDto<Guid>;
