# Этап 3. Разработка модулей и интеграция

Работа выполнена в ветке `feature/modules-integration`.

## 1. Состав решения

| Проект | Содержимое |
|---|---|
| `CarService.Contracts` | DTO, запросы, перечисления |
| `CarService.Data` | сущности, `CarServiceDbContext`, `DatabaseInitializer`, демо-данные |
| `CarService.Modules` | модули Auth, Users, Customers, Vehicles, Parts, Orders, Pricing, Reports, Common |
| `CarService.App` | WPF: тема, ViewModel, окна, диалоги, журнал |
| `CarService.Tests` | модульные и интеграционные тесты |

Реализовано больше двух модулей (требование методички): восемь модулей с интерфейсами в `CarService.Modules` (см. [modules.md](modules.md)).

## 2. Интеграция модулей

Основной сценарий — работа с заказом. `ServiceOrderService` обращается к `OrderStatusRules` (допустим ли переход или изменение), к `PricingCalculator` (пересчёт суммы), к `CarServiceDbContext` (чтение и запись в PostgreSQL) и пишет события в журнал. Результат возвращается как `OperationResult`, ViewModel показывает сообщение пользователю.

![Схема потока данных](images/dataflow.png)

Остаток запчасти списывается и возвращается в той же транзакции, что и изменение состава заказа. Сводка (`DashboardService`) читает те же таблицы и учитывает изменения сразу.

## 3. Журнал

Используется Serilog через `Microsoft.Extensions.Logging`. Файлы пишутся в `%LOCALAPPDATA%\CarService\logs\carservice-<дата>.log`, хранятся 14 дней. В журнал попадают входы пользователей (успешные и неуспешные), создание и изменение сущностей, смена статусов заказов, необработанные исключения. Пароли и хеши в журнал не пишутся.

## 4. Тесты

- Модульные (10): правила статусов, расчёт стоимости, хеширование пароля.
- Интеграционные (29): реальная PostgreSQL, отдельная база `carservice_tests`, пересоздаваемая на каждый прогон; сценарии заказа, доступ по ролям, сводка.

Пароль для подключения тесты берут из переменной `CARSERVICE_DB_PASSWORD`.

![Результат dotnet test](images/stage3-tests.png)

## 5. Структура БД

Фактические таблицы показаны в [database.md](database.md).

## 6. Интерфейс

Тёмная тема, верхняя навигация, шрифты IBM Plex. Скриншоты сняты с запущенного приложения.

![Вход](images/app-login.png)

![Обзор](images/app-dashboard.png)

![Заказы](images/app-orders.png)

![Клиенты](images/app-customers.png)

![Автомобили](images/app-vehicles.png)

![Запчасти](images/app-parts.png)

![Сотрудники](images/app-users.png)

## 7. Результат
Решение собирается, 39 тестов проходят. Известные ограничения будут разобраны на этапах 4 и 5.
