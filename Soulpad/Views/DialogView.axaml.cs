using System;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Soulpad.ViewModels;

namespace Soulpad.Views;

public partial class DialogView : UserControl
{
    private DialogViewModel? _viewModel;

    public DialogView()
    {
        InitializeComponent();
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);

        if (_viewModel != null)
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;

        _viewModel = DataContext as DialogViewModel;

        if (_viewModel != null)
            _viewModel.PropertyChanged += OnViewModelPropertyChanged;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DialogViewModel.IsVisible) && _viewModel?.IsVisible == true)
            RebuildButtons();
    }

    private void RebuildButtons()
    {
        var panel = this.FindControl<StackPanel>("ButtonPanel");
        if (panel == null || _viewModel == null) return;

        panel.Children.Clear();

        foreach (var btn in _viewModel.Buttons)
        {
            var button = new Button
            {
                Content = btn.Label,
                Command = _viewModel.ButtonClickedCommand,
                CommandParameter = btn.Result,
                Padding = new Thickness(16, 8),
                CornerRadius = new CornerRadius(8),
                FontSize = 13,
                FontWeight = FontWeight.SemiBold,
                MinWidth = 80,
                HorizontalContentAlignment = Avalonia.Layout.HorizontalAlignment.Center,
            };

            switch (btn.Style)
            {
                case "primary":
                    button.Bind(Button.BackgroundProperty, button.GetResourceObservable("DandelionPrimaryBrush"));
                    button.Bind(Button.ForegroundProperty, button.GetResourceObservable("DandelionTextBrush"));
                    break;
                case "danger":
                    button.Bind(Button.BackgroundProperty, button.GetResourceObservable("DandelionErrorBrush"));
                    button.Foreground = Brushes.White;
                    break;
                default: // secondary
                    button.Bind(Button.BackgroundProperty, button.GetResourceObservable("DandelionButtonSecondaryBgBrush"));
                    button.Bind(Button.ForegroundProperty, button.GetResourceObservable("DandelionTextSecondaryBrush"));
                    break;
            }

            panel.Children.Add(button);
        }
    }
}
