## 4. Хранилище (`{Context}.Storage`)

| ID | Правило | Проверка | Север. | Источник | Статус |
|---|---|---|---|---|---|
| <a id="qg-301"></a>QG-301 | Event Store — библиотечный `AddEventStorePostgres` (нет кастомного репозитория) | grep `AddEventStorePostgres`; grep `class .*Repository : IRepository` → fail | 🔴 | принцип #6 | применён |
| <a id="qg-302"></a>QG-302 | Read Store — библиотечный `AddReadStorePostgres` | grep `AddReadStorePostgres` | 🔴 | принцип #6 | применён |
| <a id="qg-303"></a>QG-303 | Read-модель реализует `IReadModel<TBC>` | grep `: IReadModel<` | 🔴 | SeedWorks | применён |
| <a id="qg-304"></a>QG-304 | Проекция — `IDomainEventHandler<TBC>` + `IObserver<IDomainEvent<TBC>>` | grep `IDomainEventHandler` | 🔴 | skill | применён |
| <a id="qg-305"></a>QG-305 | Проекция **идемпотентна**: принимает только более новую `Version`; повторное/старое событие не меняет MV | grep `Version` в Projection + integration test | 🔴 | skill (idempotency) | применён |
| <a id="qg-306"></a>QG-306 | Проекция пишет через `IReadModelStore.UpsertAsync` / читает `IReadRepository.GetByIdAsync` | grep `UpsertAsync` | 🔴 | skill | применён |
| <a id="qg-307"></a>QG-307 | Rebuild — библиотечный `EventStoreRebuildService` + доменный `IEventProjector`; integration test: incremental projection == rebuild из Full ES | `AddEventStoreRebuild` + behavior test | 🔴 | статья 10 (регидротация) | применён |
| <a id="qg-308"></a>QG-308 | Есть JSON-путь проекции (`ProjectFromEntryAsync`) для replay из `DomainEventEntry` | grep `ProjectFromEntryAsync` | 🟠 | статья 10 | ожидает библиотеку |
| <a id="qg-309"></a>QG-309 | Типизированная сериализация `IValueObject` по runtime-типу (`$type`-дискриминатор) через `IValueObjectSerializer`; `{}` запрещён | `ValueObjectSerializerFactory` + round-trip тест | 🟠 | отклонение Chat/BC-Journal | применён |
| <a id="qg-310"></a>QG-310 | Command DB и Read DB разделены (отдельные DbContext/схемы/БД) | наличие `CommandDbContext`/`EventStoreDbContext` + `ReadDbContext` | 🟠 | статья 10 (CQRS) |  |
| <a id="qg-311"></a>QG-311 | Сериализация VO — через `IValueObjectSerializer` (`ValueObjectSerializerFactory.Create`), не голый `JsonSerializer.Serialize` | анализатор QG311 | 🔴 | QG-309 + SeedWorks 0.9.0 | применён |
| <a id="qg-312"></a>QG-312 | Версия события = `DomainEvent.Command.Version` (новая версия агрегата); acted-on `Version` сохранён для optimistic lock; НЕ вычислять `GetEventCountAsync+1` | grep `GetEventCountAsync` → fail + regression версий | 🔴 | BE-150 + ceqrs-data-flows | применён |
| <a id="qg-313"></a>QG-313 | Consumer/projection-хендлер резолвит scoped-зависимости через `IServiceScopeFactory` на каждое событие; нет `AddSingleton<*EventHandler>` со scoped DbContext (root-scope singleton) | grep `AddSingleton<.*EventHandler>` → fail + `IServiceScopeFactory`/`CreateScope` | 🔴 | BE-134/137/138 + DTF | применён |

### Как надо: версии события

```csharp
var entry = new DomainEventEntry
{
    Id = domainEvent.Id,
    Version = domainEvent.Command.Version,
    CorrelationToken = domainEvent.CorrelationToken
};
```

`DomainEvent.Version` остаётся acted-on версией; новая версия — `Command.Version`. `GetEventCountAsync(id) + 1`, `Model.Version + 1` и `Math.Max(command.Version, Model.Version + 1)` запрещены (QG-312).

### Как надо: scoped consumer

```csharp
using var scope = scopeFactory.CreateScope();
var store = scope.ServiceProvider.GetRequiredService<IEventStoreRepository<...>>();
await store.SaveEventAsync(entry);
```
