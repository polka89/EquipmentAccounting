using EquipmentAccounting.Mobile.Services;
using Microsoft.Maui.Controls;

namespace EquipmentAccounting.Mobile;

/// <summary>Корневое приложение «Мой кабинет».</summary>
public partial class App : Application
{
    /// <summary>Создаёт навигацию и общий сервис локальных данных.</summary>
    public App()
    {
        InitializeComponent();
        var dataService = new MobileDataService();
        MainPage = new NavigationPage(new EmployeeLoginPage(dataService));
    }
}
