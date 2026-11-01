# Зависимости

## Платформа

| Компонент | Версия | Зачем |
|---|---|---|
| .NET SDK | 9.0 | сборка и запуск |
| Windows | 10/11 | запуск WPF-приложения |
| PostgreSQL | 16 | хранение данных |
| Docker Desktop | любая актуальная | запуск PostgreSQL через `docker compose` (необязательно, можно поставить СУБД локально) |

## NuGet-пакеты

| Пакет | Проект | Зачем |
|---|---|---|
| Microsoft.EntityFrameworkCore | Data | ORM |
| Npgsql.EntityFrameworkCore.PostgreSQL | Data | провайдер PostgreSQL |
| Microsoft.Extensions.DependencyInjection | Data, Modules, App | внедрение зависимостей |
| Microsoft.Extensions.Logging | Modules, App | запись событий |
| Serilog.Extensions.Logging, Serilog.Sinks.File | App | журнал в файл |
| Microsoft.Extensions.Configuration.* | App | настройки и переменные окружения |
| xunit, Microsoft.NET.Test.Sdk | Tests | тесты |

Точные версии фиксируются в `.csproj` проектов.

## Зависимости между проектами

```text
App -> Modules -> Data -> Contracts
App -> Contracts
Tests -> Modules, Data, Contracts
```

Обратных ссылок нет: `Contracts` ничего не знает о других проектах, а `Data` не знает о `Modules`.

## Секреты

Пароль базы данных не хранится в репозитории. Приложение и тесты читают его из переменной окружения `CARSERVICE_DB_PASSWORD`; для Docker Compose пароль берётся из локального файла `.env`.
