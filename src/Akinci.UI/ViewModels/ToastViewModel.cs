using CommunityToolkit.Mvvm.Input;

namespace Akinci.UI.ViewModels;

public sealed partial class ToastViewModel(string title, string message, string? actionLabel = null, Action? action = null)
{
    public string Title { get; } = title;
    public string Message { get; } = message;
    public string? ActionLabel { get; } = actionLabel;
    public bool HasMessage => Message.Length > 0;
    public bool HasAction => action != null;

    public event Action? CloseRequested;

    [RelayCommand]
    private void Run()
    {
        CloseRequested?.Invoke();
        action?.Invoke();
    }
}
