# Контракты и протоколы

Приложение — единый процесс, поэтому «протокол» здесь — это вызов интерфейса сервиса модуля из ViewModel. Все DTO лежат в `CarService.Contracts` и не содержат логики.

## DTO

| DTO | Назначение | Поля |
|---|---|---|
| `CustomerDto` | клиент | `Id`, `FullName`, `Phone`, `Email?` |
| `VehicleDto` | автомобиль | `Id`, `CustomerId`, `Make`, `Model`, `RegistrationNumber`, `Year?` |
| `CreateServiceOrderRequest` | создание заказа | `CustomerId`, `VehicleId`, `ProblemDescription`, `CreatedAt` |
| `ServiceOrderDto` | заказ | `Id`, `CustomerId`, `VehicleId`, `ProblemDescription`, `Status`, `WorkTotal`, `PartsTotal`, `TotalCost` |
| `AddWorkItemRequest` | работа в заказ | `Name`, `Description?`, `Price` |
| `WorkItemDto` | работа | `Id`, `OrderId`, `Name`, `Description?`, `Price` |
| `AddPartToOrderRequest` | запчасть в заказ | `PartId`, `Quantity`, `UnitPrice` |
| `OrderPartDto` | запчасть в заказе | `Id`, `OrderId`, `PartId`, `PartName`, `Quantity`, `UnitPrice`, `LineTotal` |
| `ChangeOrderStatusRequest` | смена статуса | `Status` |
| `ApiErrorDto` | ошибка | `ErrorCode`, `Message` |

Остальные DTO для списков и сводки (пользователи, запчасти, элементы списков, данные дашборда) добавляются вместе с реализацией модулей.

## Протокол 1. Создание заказа

![Протокол создания заказа](images/protocol-create-order.png)

| Параметр | Значение |
|---|---|
| Инициатор | ViewModel диалога «Новый заказ» (менеджер или администратор) |
| Получатель | модуль Orders, `IServiceOrderService` |
| Механизм | асинхронный вызов метода в процессе приложения, один `DbContext` на вызов |
| Точка входа | `CreateAsync(CreateServiceOrderRequest, CancellationToken)` |
| Запрос | `CustomerId`, `VehicleId`, `ProblemDescription`, `CreatedAt` |
| Успешный ответ | `OperationResult` с `ServiceOrderDetailsDto`: заказ в статусе `Created`, сумма 0 |
| Ошибки | `validation_failed` — описание короче 3 символов; `not_found` — нет клиента или автомобиля; `vehicle_owner_mismatch` — автомобиль другого клиента |
| Таймаут | командный таймаут Npgsql по умолчанию (30 секунд); отмена через `CancellationToken` |
| Повтор | автоматического повтора нет: повторная отправка создаст второй заказ, поэтому диалог блокирует кнопку на время вызова |
| Аутентификация | нужен вошедший пользователь (`ISessionContext`), любая роль |
| Версия | версия контракта 1.0, зафиксирована в `CarService.Contracts` |

Пример обмена:

| | |
|---|---|
| Запрос | клиент «Гусева Т. И.», автомобиль Lada Vesta, описание «Скрип при торможении», дата 01.12.2026 |
| Ответ | заказ № 43, статус «Принят», работы 0 ₽, запчасти 0 ₽, итого 0 ₽ |
| Ошибка | автомобиль другого клиента → `vehicle_owner_mismatch`, «Автомобиль принадлежит другому клиенту» |

## Протокол 2. Добавление запчасти в заказ

![Протокол добавления запчасти](images/protocol-add-part.png)

| Параметр | Значение |
|---|---|
| Инициатор | ViewModel страницы заказов, кнопка «Добавить» в блоке «Запчасти» |
| Получатель | модуль Orders, `IServiceOrderService`; остаток запчасти меняется в той же транзакции |
| Механизм | асинхронный вызов метода, одна транзакция EF Core |
| Точка входа | `AddPartAsync(Guid orderId, AddPartToOrderRequest, CancellationToken)` |
| Запрос | `PartId`, `Quantity`, `UnitPrice` |
| Успешный ответ | `OperationResult` с обновлённым заказом: новая строка, пересчитанные суммы; остаток запчасти уменьшен |
| Ошибки | `validation_failed` — количество ≤ 0; `not_found` — нет заказа или запчасти; `order_closed` — заказ выдан или отменён; `not_enough_stock` — не хватает остатка; `conflict` — остаток изменил другой пользователь |
| Таймаут | как в протоколе 1 |
| Повтор | при `conflict` пользователь повторяет действие; автоматический повтор не выполняется, чтобы не списать запчасть дважды |
| Аутентификация | нужен вошедший пользователь, любая роль |
| Версия | 1.0 |

Пример обмена:

| | |
|---|---|
| Запрос | заказ № 43, запчасть «Колодки тормозные передние», количество 1 |
| Ответ | в заказе строка 1 × 3 280 ₽, остаток запчасти уменьшен на 1, итого пересчитано |
| Ошибка | запросили 5, на складе 2 → `not_enough_stock`, «На складе только 2 шт.», остаток не изменился |

## Формат ошибок

Модули не бросают исключения для ожидаемых ситуаций: каждая операция возвращает `OperationResult` с полями `IsSuccess`, `Value` и `Error` (`ErrorCode`, `Message`). Сообщение показывается пользователю, код используется в тестах.
