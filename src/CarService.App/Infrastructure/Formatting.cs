using System.Globalization;
using CarService.Contracts;

namespace CarService.App.Infrastructure;

public static class Formatting
{
    private static readonly CultureInfo Russian = CultureInfo.GetCultureInfo("ru-RU");

    public static string Money(decimal value) => value.ToString("N0", Russian) + " ₽";

    public static string Date(DateOnly value) => value.ToString("dd.MM.yyyy", Russian);

    public static string MonthShort(DateOnly value) =>
        Russian.DateTimeFormat.GetAbbreviatedMonthName(value.Month).TrimEnd('.');

    public static string MonthFull(DateOnly value) =>
        Russian.TextInfo.ToTitleCase(value.ToString("MMMM yyyy", Russian));

    public static string Status(OrderStatus status) => status switch
    {
        OrderStatus.Created => "Принят",
        OrderStatus.InProgress => "В работе",
        OrderStatus.Completed => "Готов",
        OrderStatus.Issued => "Выдан",
        OrderStatus.Cancelled => "Отменён",
        _ => status.ToString()
    };

    public static string StatusAction(OrderStatus status) => status switch
    {
        OrderStatus.InProgress => "Взять в работу",
        OrderStatus.Completed => "Отметить готовым",
        OrderStatus.Issued => "Выдать клиенту",
        OrderStatus.Cancelled => "Отменить заказ",
        _ => status.ToString()
    };

    public static string Role(UserRole role) => role switch
    {
        UserRole.Administrator => "Администратор",
        UserRole.Manager => "Менеджер",
        _ => role.ToString()
    };

    public static string Number(int number) => $"№ {number:D4}";
}
