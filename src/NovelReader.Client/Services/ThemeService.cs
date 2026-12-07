using Microsoft.JSInterop;

namespace NovelReader.Client.Services;

public sealed class ThemeService : IThemeService
{
    private readonly IJSRuntime _js;

    public ThemeService(IJSRuntime js)
    {
        _js = js;
    }

    public ThemePreference Preference { get; private set; } = ThemePreference.System;

    public event Action? Changed;

    public async Task InitializeAsync()
    {
        var stored = await _js.InvokeAsync<string?>("novelReader.theme.get");
        Preference = FromStorage(stored);
        await ApplyAsync();
    }

    public async Task SetAsync(ThemePreference preference)
    {
        Preference = preference;
        await ApplyAsync();
        Changed?.Invoke();
    }

    private async Task ApplyAsync()
    {
        await _js.InvokeVoidAsync("novelReader.theme.set", ToStorage(Preference));
    }

    private static ThemePreference FromStorage(string? value) => value switch
    {
        "light" => ThemePreference.Light,
        "dark" => ThemePreference.Dark,
        _ => ThemePreference.System
    };

    private static string ToStorage(ThemePreference preference) => preference switch
    {
        ThemePreference.Light => "light",
        ThemePreference.Dark => "dark",
        _ => "system"
    };
}
