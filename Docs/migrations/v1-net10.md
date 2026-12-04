# Миграция на DTF 1.0.0 и .NET 10 LTS

Дата: 2026-12-04. Это мажорная волна runtime-библиотек и их потребителей.

## Целевые версии

| Пакет | Версия | TFM |
|---|---:|---|
| SeedWorks | 1.0.0 | `netstandard2.1;net10.0` |
| EventBus.InMemory | 1.0.0 | `net10.0` |
| CommandRepository.Postgres | 1.0.1 | `net10.0` |
| ReadRepository.Postgres | 1.0.0 | `net10.0` |
| CrossCutting | 1.0.0 | `net10.0` |

Версия `1.0.0` — semver библиотеки, не номер .NET. Целевая платформа — **.NET 10 LTS**,
не .NET 11. Зависимости пинятся по nuget.org flatcontainer, не по локальному кэшу.

Analyzer-пакеты остаются `netstandard2.0` и сохраняют независимые версии. `Testing` остаётся
`netstandard2.0`; его тесты выполняются на .NET 10.

## Базовые зависимости

- EF Core / Microsoft.Extensions: `10.0.15`;
- `System.Collections.Immutable` и `System.Text.Json` на net10.0 — встроенные, без отдельного PackageReference;
- Npgsql и Npgsql EF: `10.0.4`;
- Microsoft.Extensions.Http.Resilience: `10.11.1`;
- Microsoft.NET.Test.Sdk: `18.12.0`;
- xUnit: `2.9.3`, xunit.runner.console остаётся `2.9.2` для штатного runner;
- Autofac, MessagePack, protobuf-net, Polly и Roslyn не обновляются без отдельной необходимости.

Для `netstandard2.1` сохраняется `System.Text.Json 8.0.5`; на `net10.0` используется встроенный
System.Text.Json без лишнего PackageReference и NU1510.

<a id="monads"></a>
## Монады: что переносить, а что нет

### Единственный Obsolete: implicit Result → Task

```csharp
Result<TSuccess, TFailure> result = ...;
Task<Result<TSuccess, TFailure>> task = Task.FromResult(result);
```

Старый implicit operator помечен `Obsolete`, но продолжает работать в 1.0.0. Его удаление — отдельное
будущее решение. Семантика `Task.FromResult` идентична, включая `Result.Success(null)` и
`Result.Failure(null)`.

### Что НЕ получило Obsolete

- `Result<TSuccess,TFailure>` целиком;
- `TaskResult`;
- `MonadExtentions` (`PipeTo`, `Either`, `Do`).

У них нет настоящего BCL-аналога. Нельзя заменять их на `Nullable<T>`, ASP.NET `IResult`, `Task<T>`,
`ValueTask<T>` или `Lazy<T>`: это меняет failure/cancellation/eagerness/null-семантику. Для `TaskResult`
отдельно важны callback-исключения и отмена; поверхностная замена на `Task<T>` некорректна.

### CommandRepository: migrations assembly потребителя (1.0.1)

Не используй порядок `AddDbContext` и ручной `AddSingleton<DbContextOptions<EventStoreDbContext>>` как обход.
В 1.0.0 `AddEventStorePostgres` жёстко задавал migrations assembly самой библиотеки; 1.0.1 добавляет штатный
provider-настройщик и сохраняет прежний default при его отсутствии:

```csharp
builder.Services.AddEventStorePostgres<IJournal, IJournalAnemicModel>(
    connectionString,
    configureOptions: null,
    configureNpgsql: npgsql => npgsql
        .MigrationsAssembly("Journal.Storage")
        .EnableRetryOnFailure());
```

ReadRepository.Postgres уже вычисляет migrations assembly из `TDbContext` и такого workaround не требует.

## Намеренно вне стабильной 1.0.0

- EventBus.Kafka и EventBus.Postgres: ранее доказанные consumer/dispatch/commit-дефекты;
- CommandRepository.Mongo: незавершённые read/replay-стратегии;
- AbstractAggregate/AbstractAggregate.Postgres: legacy;
- Dal: незавершённый и непакетный код;
- Redis/Scylla без integration-доказательства — отдельная волна, не автоматический 1.0.0.

## Порядок публикации и пилот

1. Сначала SeedWorks 1.0.0: сборка, тесты, publish, flatcontainer.
2. Затем адаптеры 1.0.0: только после доступности SeedWorks 1.0.0, иначе NU1102 является правильным
   барьером, а не поводом для локальной подмены версии.
3. Пилот @BE: .NET 10 + пять runtime-пакетов 1.0.0 + текущие анализаторы; миграция Obsolete без
   suppressions, полный build/test и CI.
