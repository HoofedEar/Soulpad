using System;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Soulpad.Services;

namespace Soulpad.ViewModels;

public partial class PasswordDialogViewModel : ViewModelBase
{
    private readonly IStorageService _storage;
    private readonly Action<byte[]> _onUnlocked;

    [ObservableProperty]
    private string _password = string.Empty;

    [ObservableProperty]
    private string _confirmPassword = string.Empty;

    [ObservableProperty]
    private string _errorMessage = string.Empty;

    [ObservableProperty]
    private bool _isFirstRun;

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private bool _lockedDueToInactivity;

    // First-run acknowledgment
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowPasswordEntry))]
    private bool _showAcknowledgment;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ProceedToCreatePasswordCommand))]
    private bool _hasAcknowledged;

    // Forgot password flow
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowPasswordEntry))]
    private bool _showForgotInfo;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowPasswordEntry))]
    private bool _showResetConfirm;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ConfirmResetCommand))]
    private string _resetConfirmText = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowPasswordEntry))]
    private bool _showFAQ;

    public bool ShowPasswordEntry => !ShowForgotInfo && !ShowResetConfirm && !ShowAcknowledgment && !ShowFAQ;

    public PasswordDialogViewModel(IStorageService storage, Action<byte[]> onUnlocked, bool lockedDueToInactivity = false)
    {
        _storage = storage;
        _onUnlocked = onUnlocked;
        _isFirstRun = !storage.HasExistingPassword();
        _lockedDueToInactivity = lockedDueToInactivity;
        _showAcknowledgment = _isFirstRun;
    }

    partial void OnPasswordChanged(string value)
    {
        if (ErrorMessage.Length > 0)
            ErrorMessage = string.Empty;
    }

    [RelayCommand]
    private async Task UnlockAsync()
    {
        ErrorMessage = string.Empty;

        if (string.IsNullOrWhiteSpace(Password))
        {
            ErrorMessage = "Please enter a password.";
            return;
        }

        if (IsFirstRun)
        {
            if (Password.Length < 10)
            {
                ErrorMessage = "Password must be at least 10 characters.";
                return;
            }

            if (Password != ConfirmPassword)
            {
                ErrorMessage = "Passwords do not match.";
                return;
            }

            IsBusy = true;
            try
            {
                await _storage.InitializePasswordAsync(Password);
                var key = await _storage.VerifyPasswordAsync(Password);
                if (key != null)
                    _onUnlocked(key);
            }
            finally
            {
                IsBusy = false;
            }
        }
        else
        {
            IsBusy = true;
            try
            {
                var key = await _storage.VerifyPasswordAsync(Password);
                if (key != null)
                {
                    _onUnlocked(key);
                }
                else
                {
                    ErrorMessage = "Incorrect password.";
                }
            }
            finally
            {
                IsBusy = false;
            }
        }
    }

    private bool CanProceedToCreatePassword() => HasAcknowledged;

    [RelayCommand(CanExecute = nameof(CanProceedToCreatePassword))]
    private void ProceedToCreatePassword()
    {
        ShowAcknowledgment = false;
    }

    [RelayCommand]
    private void ForgotPassword()
    {
        ShowForgotInfo = true;
    }

    [RelayCommand]
    private void ShowFAQScreen()
    {
        ShowFAQ = true;
    }

    [RelayCommand]
    private void BackToPassword()
    {
        ShowForgotInfo = false;
        ShowResetConfirm = false;
        ShowFAQ = false;
        ResetConfirmText = string.Empty;
    }

    [RelayCommand]
    private void ShowResetStep()
    {
        ShowForgotInfo = false;
        ShowResetConfirm = true;
        ResetConfirmText = string.Empty;
    }

    [RelayCommand]
    private void BackToForgotInfo()
    {
        ShowResetConfirm = false;
        ShowForgotInfo = true;
        ResetConfirmText = string.Empty;
    }

    private bool CanConfirmReset() =>
        string.Equals(ResetConfirmText?.Trim(), "RESET", StringComparison.Ordinal);

    [RelayCommand(CanExecute = nameof(CanConfirmReset))]
    private async Task ConfirmResetAsync()
    {
        IsBusy = true;
        try
        {
            await _storage.ResetAllDataAsync();

            // Switch to first-run mode with acknowledgment
            ShowResetConfirm = false;
            IsFirstRun = true;
            ShowAcknowledgment = true;
            HasAcknowledged = false;
            LockedDueToInactivity = false;
            Password = string.Empty;
            ConfirmPassword = string.Empty;
            ResetConfirmText = string.Empty;
            ErrorMessage = string.Empty;
            ShowFAQ = false;
        }
        finally
        {
            IsBusy = false;
        }
    }
}
