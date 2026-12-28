using System.Net;

namespace PieceOfCake.Client.Api;

/// <param name="Text">For the user, in their language.</param>
/// <param name="Status">Empty when the API didn't answer.</param>
public record ApiError(string Text, HttpStatusCode? Status = null);
