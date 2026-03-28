using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Soulpad.ViewModels;

namespace Soulpad.Views;

public partial class PasswordDialogView : UserControl
{
    public PasswordDialogView()
    {
        InitializeComponent();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);

        Dispatcher.UIThread.Post(() =>
        {
            var passwordInput = this.FindControl<TextBox>("PasswordInput");
            passwordInput?.Focus();
        }, DispatcherPriority.Loaded);

        var password = this.FindControl<TextBox>("PasswordInput");
        var confirm = this.FindControl<TextBox>("ConfirmPasswordInput");
        var resetConfirm = this.FindControl<TextBox>("ResetConfirmInput");

        if (password != null)
            password.KeyDown += OnPasswordKeyDown;
        if (confirm != null)
            confirm.KeyDown += OnPasswordKeyDown;
        if (resetConfirm != null)
            resetConfirm.KeyDown += OnResetConfirmKeyDown;
    }

    private void OnPasswordKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && DataContext is PasswordDialogViewModel vm)
        {
            if (vm.UnlockCommand.CanExecute(null))
                vm.UnlockCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void OnResetConfirmKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && DataContext is PasswordDialogViewModel vm)
        {
            if (vm.ConfirmResetCommand.CanExecute(null))
                vm.ConfirmResetCommand.Execute(null);
            e.Handled = true;
        }
    }
}
