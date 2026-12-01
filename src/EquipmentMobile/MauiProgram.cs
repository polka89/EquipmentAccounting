using Microsoft.Maui;
using Microsoft.Maui.Hosting;

namespace EquipmentAccounting.Mobile;

/// <summary>Настраивает запуск приложения .NET MAUI.</summary>
public static class MauiProgram
{
    /// <summary>Создаёт MAUI-приложение с Android-платформой.</summary>
    /// <returns>Сконфигурированный экземпляр MAUI-приложения.</returns>
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>();
        return builder.Build();
    }
}
