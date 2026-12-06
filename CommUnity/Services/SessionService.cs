namespace CommUnity.Services;

public class SessionService
{
    public string? CurrentUserEmail => UserSession.CurrentUser?.Email;
}
