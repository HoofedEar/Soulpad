using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Data.Core;
using Avalonia.Data.Core.Plugins;
using System.Linq;
using Avalonia.Markup.Xaml;
using Microsoft.Extensions.DependencyInjection;
using Soulpad.Services;
using Soulpad.ViewModels;
using Soulpad.Views;

namespace Soulpad;

public partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            DisableAvaloniaDataAnnotationValidation();

            var services = new ServiceCollection();
            services.AddSingleton<IStorageLocationService, StorageLocationService>();
            services.AddSingleton<ICryptoService, CryptoService>();
            services.AddSingleton<IStorageService, StorageService>();
            services.AddSingleton<ISettingsService, SettingsService>();
            services.AddSingleton<StorageMigrationService>();
            services.AddSingleton<MainWindowViewModel>();

            var provider = services.BuildServiceProvider();

            // Validate that the configured data directory is reachable
            var storageLocation = provider.GetRequiredService<IStorageLocationService>();
            if (storageLocation.IsCustomLocation && !storageLocation.IsDataDirectoryAccessible())
            {
                // Clear the custom location and fall back to default —
                // the user will see the password dialog for the default vault
                storageLocation.ClearCustomLocation();

                // Re-build services with the default location
                services = new ServiceCollection();
                services.AddSingleton<IStorageLocationService, StorageLocationService>();
                services.AddSingleton<ICryptoService, CryptoService>();
                services.AddSingleton<IStorageService, StorageService>();
                services.AddSingleton<ISettingsService, SettingsService>();
                services.AddSingleton<StorageMigrationService>();
                services.AddSingleton<MainWindowViewModel>();
                provider = services.BuildServiceProvider();
            }

            desktop.MainWindow = new MainWindow
            {
                DataContext = provider.GetRequiredService<MainWindowViewModel>(),
            };
        }

        base.OnFrameworkInitializationCompleted();
    }

    private void DisableAvaloniaDataAnnotationValidation()
    {
        var dataValidationPluginsToRemove =
            BindingPlugins.DataValidators.OfType<DataAnnotationsValidationPlugin>().ToArray();

        foreach (var plugin in dataValidationPluginsToRemove)
        {
            BindingPlugins.DataValidators.Remove(plugin);
        }
    }
}
