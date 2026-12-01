# Этап 5. Инспекция кода

Ветка `chore/code-inspection`. Инспекция выполнена инструментами и просмотром кода: `dotnet format --verify-no-changes`, сборка со стандартными и расширенными анализаторами (`-p:AnalysisMode=Recommended -p:EnforceCodeStyleInBuild=true`), повторный прогон тестов.

## 1. Проверка форматирования до правок

![dotnet format до правок](images/stage5-format-before.png)

## 2. Таблица замечаний

| № | Место | Замечание | Серьёзность | Решение |
|---|---|---|---|---|
| 1 | `DatabaseFixture.cs`, `OrderCreateDialogViewModel.cs`, `UserDialogView.xaml.cs` | Нарушен порядок директив `using` (IMPORTS) | низкая | Исправлено `dotnet format`, отдельный коммит |
| 2 | `CustomerService`, `PartService`, `VehicleService`, `ServiceOrderService` | CA1304/CA1311: `ToLower()` поисковой строки зависит от языка системы (например, турецкая «I») | средняя | Заменено на `ToLowerInvariant()` |
| 3 | `OrdersViewModel.cs` | CA1826: `FirstOrDefault()` на индексируемом списке | низкая | Заменено на обращение по индексу |
| 4 | `VehicleService`, `ServiceOrderService` | После исправления D1 номера хранятся кириллицей, поэтому поиск по латинскому вводу (`x123kh`) мог не находить автомобиль | средняя | Поисковая строка для номера нормализуется `NormalizePlate`; добавлен тест `VehicleSearch_FindsCyrillicPlateByLatinInput` |
| 5 | `PartDialogViewModel`, `VehicleDialogViewModel` | CA1305: `ToString()` чисел без указания культуры | низкая | Не меняется: значения показываются и разбираются в форме пользователя в текущей культуре, смена на инвариантную нарушила бы ввод |
| 6 | Модули, `App.xaml.cs`, ViewModel | CA1848: вызовы `logger.LogX` вместо `LoggerMessage` | информационная | Не меняется: событий немного, читаемость важнее; выигрыш по скорости не измерим для настольного приложения |
| 7 | `OperationResult<T>` | CA1000: статические фабрики `Ok`/`Fail` в обобщённом типе | информационная | Не меняется: сознательный приём, используется во всех модулях |
| 8 | `ViewModelBase.Log` | Статическое изменяемое свойство для журнала | информационная | Оставлено: задаётся один раз при старте, вынос в DI потребовал бы изменить все ViewModel |

Предупреждений компилятора в обычной сборке нет. Полный список расширенных анализаторов не включён в сборку постоянно, чтобы CA1848 и подобные правила не шумели.

## 3. Результат после правок

![dotnet format после правок](images/stage5-format-after.png)

![dotnet build](images/stage5-build.png)

![dotnet test](images/stage5-tests.png)

Форматирование проходит без замечаний, сборка — 0 предупреждений и 0 ошибок, тестов 44 (добавлен тест поиска), все проходят.

## 4. Итог по проекту

Пять этапов выполнены в отдельных ветках `docs/project-artifacts`, `chore/git-setup`, `feature/modules-integration`, `fix/module-debugging`, `chore/code-inspection`; теги `v0.1.0`–`v0.3.0` и `v1.0.0`.
