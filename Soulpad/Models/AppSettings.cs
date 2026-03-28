using System.Runtime.InteropServices;

namespace Soulpad.Models;

public class AppSettings
{
    public static string DefaultEditorFont { get; } =
        RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? "Garamond" :
        RuntimeInformation.IsOSPlatform(OSPlatform.OSX) ? "Georgia" :
        "DejaVu Sans Mono";

    public string Theme { get; set; } = "System"; // "Light", "Dark", "System"
    public string EditorFont { get; set; } = DefaultEditorFont;
    public int EditorFontSize { get; set; } = 18;
    public int InactivityLockSeconds { get; set; } = 60;
    public bool PrivacyOverlayEnabled { get; set; } = true;
    public int AutoSaveDelayMs { get; set; } = 3000;
    public bool ReadableLineLength { get; set; } = true;
    public string DateTimeFormat { get; set; } = "12h"; // "12h", "24h"
}
