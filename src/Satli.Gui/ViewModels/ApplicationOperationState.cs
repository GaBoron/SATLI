using CommunityToolkit.Mvvm.ComponentModel;
using Satli_Gui.Localization;

namespace Satli_Gui.ViewModels;

public sealed class ApplicationOperationState : ObservableObject
{
    private bool _isBusy;
    private string _statusMessage = UiText.Get("Ready");

    public GameLoadingProgress GameLoading { get; } = new();

    public bool IsBusy
    {
        get => _isBusy;
        private set => SetProperty(ref _isBusy, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    public bool TryBegin()
    {
        if (IsBusy)
        {
            return false;
        }
        IsBusy = true;
        return true;
    }

    public void SetStatus(string message) => StatusMessage = message;

    public void Complete()
    {
        StatusMessage = UiText.Get("Ready");
        IsBusy = false;
    }
}
