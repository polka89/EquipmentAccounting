using System.Collections.ObjectModel;
using EquipmentAccounting.Core.Models;
using EquipmentAccounting.Mobile.Services;
using Microsoft.Maui.Controls;

namespace EquipmentAccounting.Mobile;

/// <summary>Показывает технику, закреплённую за выбранным сотрудником.</summary>
public partial class EquipmentListPage : ContentPage
{
    private readonly MobileDataService _dataService;
    private readonly Employee _employee;
    private readonly ObservableCollection<EquipmentItem> _equipment = [];

    /// <summary>Создаёт список закреплённой техники сотрудника.</summary>
    /// <param name="dataService">Сервис локальной базы данных.</param>
    /// <param name="employee">Выбранный сотрудник.</param>
    internal EquipmentListPage(MobileDataService dataService, Employee employee)
    {
        InitializeComponent();
        _dataService = dataService;
        _employee = employee;
        EmployeeLabel.Text = $"{employee.DisplayName} · {employee.Department}";
        EquipmentCollectionView.ItemsSource = _equipment;
    }

    /// <summary>Обновляет список при открытии экрана.</summary>
    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await RefreshEquipmentAsync();
    }

    private async Task RefreshEquipmentAsync()
    {
        try
        {
            IReadOnlyList<EquipmentItem> items = await _dataService.GetAssignedEquipmentAsync(_employee.Id);
            _equipment.Clear();
            foreach (EquipmentItem item in items) _equipment.Add(item);
        }
        catch (Exception exception)
        {
            await DisplayAlert("Ошибка обновления", $"Не удалось загрузить список техники. {exception.Message}", "OK");
        }
    }

    private async void RefreshButton_Clicked(object sender, EventArgs e) => await RefreshEquipmentAsync();

    private async void EquipmentCollectionView_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is not EquipmentItem item) return;
        EquipmentCollectionView.SelectedItem = null;
        await Navigation.PushAsync(new EquipmentDetailPage(item));
    }
}
