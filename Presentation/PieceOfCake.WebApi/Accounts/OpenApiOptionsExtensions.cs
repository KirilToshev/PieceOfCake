using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace PieceOfCake.WebApi.Accounts;

public static class OpenApiOptionsExtensions
{
    private const string Token = "Token";

    /// <summary>
    /// Gives Swagger its "Authorize" button, and a lock on every endpoint that needs a signed-in user.
    /// </summary>
    public static OpenApiOptions AddLogin (this OpenApiOptions options) => options
        .AddDocumentTransformer((document, _, _) =>
        {
            document.AddComponent<IOpenApiSecurityScheme>(Token, new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                Description = "Call `POST /api/account/login` and paste the `accessToken` from the answer here."
            });
            return Task.CompletedTask;
        })
        .AddOperationTransformer((operation, context, _) =>
        {
            var metadata = context.Description.ActionDescriptor.EndpointMetadata;
            if (metadata.OfType<IAuthorizeData>().Any() && !metadata.OfType<IAllowAnonymous>().Any())
                operation.Security = [new() { [new OpenApiSecuritySchemeReference(Token, context.Document)] = [] }];
            return Task.CompletedTask;
        });
}
