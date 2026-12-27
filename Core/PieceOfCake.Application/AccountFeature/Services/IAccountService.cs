namespace PieceOfCake.Application.AccountFeature.Services;

public interface IAccountService
{
    Task DeleteMyAccountAsync (CancellationToken cancellationToken);
}
