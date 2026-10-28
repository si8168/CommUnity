namespace CommUnity.Services;

// A minimal in-memory sign-in context for the existing local-database prototype.
// This is NOT a substitute for production authentication.
public class SessionService
{
    public string? CurrentUserEmail { get; set; }
}
