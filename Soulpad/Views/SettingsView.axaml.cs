using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Soulpad.ViewModels;

namespace Soulpad.Views;

public partial class SettingsView : UserControl
{
    public SettingsView()
    {
        InitializeComponent();

        DataContextChanged += (_, _) =>
        {
            if (DataContext is SettingsViewModel vm)
            {
                vm.FolderPickerRequested += OnFolderPickerRequested;
            }
        };
    }

    private async Task<string?> OnFolderPickerRequested()
    {
        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel == null) return null;

        var folders = await topLevel.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "Choose Storage Location",
            AllowMultiple = false,
        });

        if (folders.Count == 0) return null;

        return folders[0].TryGetLocalPath();
    }
}
