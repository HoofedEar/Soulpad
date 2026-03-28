using System;
using System.Collections.Generic;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Soulpad.ViewModels;

public partial class DialogViewModel : ViewModelBase
{
    private Action<string>? _onResult;

    [ObservableProperty]
    private string _title = string.Empty;

    [ObservableProperty]
    private string _message = string.Empty;

    [ObservableProperty]
    private bool _isVisible;

    public List<DialogButton> Buttons { get; } = new();

    public void Show(string title, string message, List<DialogButton> buttons, Action<string> onResult)
    {
        Title = title;
        Message = message;
        _onResult = onResult;

        Buttons.Clear();
        foreach (var btn in buttons)
            Buttons.Add(btn);

        OnPropertyChanged(nameof(Buttons));
        IsVisible = true;
    }

    [RelayCommand]
    private void ButtonClicked(string result)
    {
        IsVisible = false;
        var callback = _onResult;
        _onResult = null;
        callback?.Invoke(result);
    }
}

public class DialogButton
{
    public string Label { get; set; } = string.Empty;
    public string Result { get; set; } = string.Empty;
    public string Style { get; set; } = "secondary"; // "primary", "secondary", "danger"
}
