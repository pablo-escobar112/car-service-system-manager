# Система управления автосервисом

Курсовой проект: клиент-серверная система для автосервиса на C# / .NET 9. Настольное приложение (WPF) работает через HTTP API сервера, сервер хранит данные в PostgreSQL.

Система ведёт клиентов и их автомобили, заказы на обслуживание (работы, запчасти, статусы), склад запчастей и показывает сводку по работе сервиса. Вход выполняется по логину и паролю, есть две роли: администратор и менеджер.

## Возможности

- вход по логину и паролю, роли «Администратор» и «Менеджер», права проверяет сервер;
- клиенты и автомобили с привязкой к владельцу;
- заказы: создание, работы, запчасти, смена статуса, автоматический расчёт стоимости;
- склад запчастей: поступление и корректировка остатка, списание при добавлении запчасти в заказ;
- сводка: заказы в работе, выручка по месяцам, запчасти с низким остатком;
- сотрудники и их доступ (только администратор), заблокированный сотрудник сразу теряет доступ.

## Архитектура

```text
CarService.App (WPF)  --HTTP/JSON-->  CarService.Server (ASP.NET Core)  -->  PostgreSQL
                                        |
                                        +-- CarService.Modules (бизнес-логика)
                                        +-- CarService.Data (EF Core, Npgsql)
```

- Клиент не подключается к базе данных и не хранит её параметров: в `src/CarService.App/appsettings.json` только адрес сервера (`Server:Url`).
- Сервер выдаёт токен сессии после входа (`POST /api/auth/login`), клиент передаёт его в заголовке `Authorization: Bearer`.
- Таблицы создаёт сервер при первом запуске.

## Структура проекта

| Путь | Назначение |
|---|---|
| `src/CarService.Server` | сервер: HTTP API, вход и сессии сотрудников, проверка прав, создание базы при запуске |
| `src/CarService.App` | настольное приложение WPF: окна, ViewModel, клиент API (`Infrastructure/Server`) |
| `src/CarService.Modules` | бизнес-логика: авторизация, сотрудники, клиенты, автомобили, склад, заказы, расчёт стоимости, сводка |
| `src/CarService.Data` | сущности, `DbContext` EF Core, создание базы и демо-данные |
| `src/CarService.Contracts` | DTO и запросы, общие для сервера и клиента |
| `tests/CarService.Tests` | модульные и интеграционные тесты, тесты HTTP API сервера |
| `docker-compose.yml` | PostgreSQL, сервер и тесты в Docker |
| `Dockerfile.server`, `Dockerfile.tests` | образы сервера и тестов |
| `.github/workflows/tests.yml` | GitHub Actions: сборка сервера и клиента, тесты, образ сервера |
| `docs/` | документация и отчёты по этапам |

## Технологии

- C# 13 / .NET 9, WPF, ASP.NET Core (minimal API);
- PostgreSQL 16, Entity Framework Core + Npgsql;
- Serilog (журнал клиента в файл);
- xUnit, Microsoft.AspNetCore.Mvc.Testing;
- Docker Compose, GitHub Actions.

## Быстрый старт (Windows, PowerShell)

Нужны .NET SDK 9 и Docker Desktop.

1. Создайте `.env` в корне проекта. Если на компьютере уже установлен PostgreSQL и порт 5432 занят, укажите другой порт:

```powershell
Set-Content .env "CARSERVICE_DB_PASSWORD=ваш-пароль`nCARSERVICE_DB_PORT=5433"
```

2. Запустите PostgreSQL и сервер:

```powershell
docker compose up -d --build
docker compose ps
curl.exe http://localhost:5080/health
```

Должны работать контейнеры `carservice-postgres` и `carservice-server`, проверка отвечает `{"status":"ok"}`.

3. Запустите настольное приложение:

```powershell
dotnet run --project src/CarService.App
```

При первом запуске приложение предложит создать учётную запись администратора.

### Вариант без Docker (установленный PostgreSQL)

```powershell
# окно 1: сервер (база carservice создаётся автоматически)
$env:CARSERVICE_DB_PASSWORD = "пароль-пользователя-postgres"
dotnet run --project src/CarService.Server

# окно 2: приложение
dotnet run --project src/CarService.App
```

Параметры базы сервера — в `src/CarService.Server/appsettings.json` (раздел `Database`) или в переменных `Database__Host`, `Database__Port` и т. д. Сервер слушает `http://0.0.0.0:5080`.

### Настройки

| Где | Параметр | По умолчанию |
|---|---|---|
| `.env` | `CARSERVICE_DB_PASSWORD` | обязателен |
| `.env` | `CARSERVICE_DB_PORT` — порт PostgreSQL на компьютере | `5432` |
| `.env` | `CARSERVICE_SERVER_PORT` — порт сервера на компьютере | `5080` |
| `.env` | `CARSERVICE_SEED_DEMO` — демо-данные | `false` |
| `src/CarService.App/appsettings.json` | `Server:Url` — адрес сервера для клиента | `http://localhost:5080` |

Пароль PostgreSQL применяется только при первом создании тома. Если он изменился, а данные не нужны: `docker compose down -v`, затем `docker compose up -d --build`.

## HTTP API (основное)

| Метод и путь | Назначение |
|---|---|
| `GET /health` | проверка сервера |
| `GET /api/setup/status`, `POST /api/setup/admin` | первичная настройка: первый администратор |
| `POST /api/auth/login`, `POST /api/auth/logout`, `GET /api/auth/me` | вход, выход, текущий сотрудник |
| `/api/users` | сотрудники, блокировка (`POST /api/users/{id}/active`) |
| `/api/customers`, `/api/vehicles` | клиенты и автомобили |
| `/api/parts` | склад: `receive` — поступление, `adjust` — корректировка |
| `/api/orders` | заказы, статусы, работы, запчасти |
| `GET /api/dashboard` | сводка |

Без токена защищённые маршруты отвечают 401, ошибки бизнес-правил — 422 с телом `{ "errorCode", "message" }`.

## Тесты

Нужен работающий PostgreSQL:

```powershell
$env:CARSERVICE_DB_PASSWORD = "ваш-пароль"
$env:CARSERVICE_TEST_HOST = "localhost"
dotnet test tests/CarService.Tests
```

Целиком в Docker: `docker compose --profile tests run --rm tests`. Те же проверки выполняет GitHub Actions при каждом push в `main`.

## Интерфейс

![Заказы](docs/images/app-orders.png)

![Обзор](docs/images/app-dashboard.png)

## Документация

- [Назначение и границы проекта](docs/project-scope.md)
- [Модули](docs/modules.md)
- [Архитектура](docs/architecture.md)
- [База данных](docs/database.md)
- [Зависимости](docs/dependencies.md)
- [Контракты и протоколы](docs/contracts.md)
- [Стратегия тестирования](docs/testing.md)
- [Изменения по замечаниям](docs/changes-after-review.md)
- [Правила Git](docs/version-control.md)
- [Отчёт по этапу 1](docs/stage-1-report.md)
- [Отчёт по этапу 2](docs/stage-2-report.md)
- [Отчёт по этапу 3](docs/stage-3-report.md)
- [Отчёт по этапу 4](docs/stage-4-report.md)
- [Отчёт по этапу 5](docs/stage-5-report.md)
- [Архитектурные решения](docs/decisions/)
