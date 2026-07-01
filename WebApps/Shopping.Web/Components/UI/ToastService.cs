namespace Shopping.Web.Components.UI;

public enum ToastSeverity
{
    Info,
    Success,
    Warning,
    Danger,
}

public sealed class ToastService
{
    /// <summary>Raised when a toast should appear in the shell.</summary>
    public event Action<string, ToastSeverity>? ToastRequested;

    public void Show(string message, ToastSeverity severity = ToastSeverity.Info)
    {
        if (string.IsNullOrWhiteSpace(message))
            return;
        ToastRequested?.Invoke(message.Trim(), severity);
    }
}
