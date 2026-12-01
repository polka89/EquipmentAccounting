using System.Windows;
using EquipmentAccounting.Core.Models;

namespace EquipmentAccounting.Desktop;

/// <summary>Диалог добавления или редактирования карточки сотрудника.</summary>
public partial class EmployeeEditWindow : Window
{
    private readonly int _employeeId;

    /// <summary>Создаёт форму с подразделениями и должностями из справочников.</summary>
    /// <param name="employee">Изменяемая запись либо null для новой.</param>
    /// <param name="departments">Доступные подразделения.</param>
    /// <param name="positions">Доступные должности.</param>
    public EmployeeEditWindow(Employee? employee, IReadOnlyList<string> departments, IReadOnlyList<string> positions)
    {
        InitializeComponent();
        DepartmentPicker.ItemsSource = departments;
        PositionPicker.ItemsSource = positions;
        if (employee is null)
        {
            if (departments.Count > 0) DepartmentPicker.SelectedIndex = 0;
            if (positions.Count > 0) PositionPicker.SelectedIndex = 0;
            return;
        }

        Title = "Редактирование сотрудника";
        _employeeId = employee.Id;
        DisplayNameBox.Text = employee.DisplayName;
        DepartmentPicker.SelectedItem = employee.Department;
        PositionPicker.SelectedItem = employee.Position;
    }

    /// <summary>Возвращает данные сотрудника после сохранения.</summary>
    public Employee? Result { get; private set; }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(DisplayNameBox.Text))
        {
            ValidationMessage.Text = "Введите отображаемое имя сотрудника.";
            return;
        }
        if (DepartmentPicker.SelectedItem is not string department || PositionPicker.SelectedItem is not string position)
        {
            ValidationMessage.Text = "Выберите подразделение и должность из справочников.";
            return;
        }

        Result = new Employee
        {
            Id = _employeeId,
            DisplayName = DisplayNameBox.Text.Trim(),
            Department = department,
            Position = position
        };
        DialogResult = true;
    }
}
