using EquipmentAccounting.Core.Models;
using EquipmentAccounting.Mobile.Services;
using Microsoft.Maui.Controls;

namespace EquipmentAccounting.Mobile;

/// <summary>Позволяет выбрать сотрудника из локальной базы.</summary>
public partial class EmployeeLoginPage : ContentPage
{
    private readonly MobileDataService _dataService;

    /// <summary>Создаёт экран выбора сотрудника.</summary>
    /// <param name="dataService">Сервис локальной базы данных.</param>
    internal EmployeeLoginPage(MobileDataService dataService)
    {
        InitializeComponent();
        _dataService = dataService;
    }

    /// <summary>Загружает сотрудников и создаёт демонстрационные записи при первом запуске.</summary>
    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await LoadEmployeesAsync();
    }

    private async Task LoadEmployeesAsync()
    {
        try
        {
            await _dataService.EnsureInitializedAsync();
            IReadOnlyList<Employee> employees = await _dataService.GetEmployeesAsync();
            EmployeePicker.ItemsSource = employees;
            if (employees.Count > 0 && EmployeePicker.SelectedIndex < 0) EmployeePicker.SelectedIndex = 0;
        }
        catch (Exception exception)
        {
            await DisplayAlert("Ошибка загрузки", $"Не удалось открыть базу сотрудников. {exception.Message}", "OK");
        }
    }

    private async void LoginButton_Clicked(object sender, EventArgs e)
    {
        if (EmployeePicker.SelectedItem is not Employee employee)
        {
            await DisplayAlert("Выбор сотрудника", "Сначала выберите сотрудника из списка.", "OK");
            return;
        }

        await Navigation.PushAsync(new EquipmentListPage(_dataService, employee));
    }

    private async void RefreshButton_Clicked(object sender, EventArgs e) => await LoadEmployeesAsync();
}
