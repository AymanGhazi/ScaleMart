namespace Shopping.Web.Authentication;

/// <summary>
/// Scoped service that signals when the user's session has expired and a fresh
/// login is required. <see cref="BearerTokenHandler"/> sets the flag; the
/// application layout polls it and redirects to <c>/login</c>.
/// </summary>
public sealed class SessionExpiredService
{
    public bool IsExpired { get; private set; }

    public event Action? OnExpired;

    public void NotifyExpired()
    {
        if (IsExpired) return;
        IsExpired = true;
        OnExpired?.Invoke();
    }

    public void Reset() => IsExpired = false;
}
