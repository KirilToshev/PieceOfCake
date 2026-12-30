namespace PieceOfCake.Web.Accounts;

/// <summary>
/// The addresses of the pages for people who aren't signed in. Each passes on the invitation that someone opened,
/// so they get back to it after creating an account. In the address, it also survives when the page is loaded again.
/// </summary>
public static class SignInPages
{
    /// <summary>
    /// The page of the invitation, or else the first one. Both show the form to sign in, and their content after that.
    /// </summary>
    public static string SignIn(string? invitation) =>
        string.IsNullOrEmpty(invitation) ? "" : $"invitation/{Uri.EscapeDataString(invitation)}";

    public static string Register(string? invitation) => WithInvitation("register", invitation);

    public static string ForgotPassword(string? invitation) => WithInvitation("forgot-password", invitation);

    private static string WithInvitation(string page, string? invitation) =>
        string.IsNullOrEmpty(invitation) ? page : $"{page}?invitation={Uri.EscapeDataString(invitation)}";
}
