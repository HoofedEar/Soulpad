using System;
using Soulpad.Models;

namespace Soulpad.Services;

public interface ISettingsService
{
    AppSettings Settings { get; }
    void Save();
    event Action? SettingsChanged;
}
