using Android.App;
using Android.Runtime;
using Microsoft.Maui;
using Microsoft.Maui.Hosting;

namespace EquipmentAccounting.Mobile;

/// <summary>Создаёт MAUI-приложение в процессе Android.</summary>
[Application]
public sealed class MainApplication : MauiApplication
{
    /// <summary>Создаёт объект Android-приложения.</summary>
    /// <param name="handle">Дескриптор Android.</param>
    /// <param name="ownership">Владение дескриптором Android.</param>
    public MainApplication(IntPtr handle, JniHandleOwnership ownership) : base(handle, ownership)
    {
    }

    /// <summary>Возвращает настроенный экземпляр MAUI.</summary>
    /// <returns>Экземпляр MAUI-приложения.</returns>
    protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();
}
