using Android.App;
using Android.Content.PM;
using Microsoft.Maui;

namespace EquipmentAccounting.Mobile;

/// <summary>Запускает MAUI-интерфейс на Android.</summary>
[Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true,
    ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode |
                           ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
public sealed class MainActivity : MauiAppCompatActivity
{
}
