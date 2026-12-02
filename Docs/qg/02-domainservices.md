## 2. Доменные сервисы (`{Context}.DomainServices`)

| ID | Правило | Проверка | Север. | Источник | Статус |
|---|---|---|---|---|---|
| <a id="qg-101"></a>QG-101 | `AggregateProvider` загружает агрегат и **декорирует** его `Notifier` | grep `PipeTo(Aggregate.Create` + `PipeNotifierToContract` | 🔴 | статья 7 |  |
| <a id="qg-102"></a>QG-102 | При промахе провайдер собирает агрегат из `DefaultAnemicModel` | grep `?? DefaultAnemicModel.Create` | 🔴 | статья 7 |  |
| <a id="qg-103"></a>QG-103 | `Notifier` — декоратор бизнес-методов: реализует интерфейс агрегата и `IObservable<AggregateResult<...>>` | анализатор QG103 | 🔴 | статья 7 | применён |
| <a id="qg-104"></a>QG-104 | `BusAdapter` **только публикует**; сохранение — в отдельном `*EventStoreHandler` | анализатор QG104 | 🔴 | статья 7 + ceqrs-data-flows | применён |
| <a id="qg-105"></a>QG-105 | `RegisterDependencies` регистрирует провайдер и наблюдателя | grep `RegisterType<.*Provider` + `IObserver<AggregateResult` | 🔴 | skill |  |
| <a id="qg-106"></a>QG-106 | Нет самодельных реализаций `IEventBus`/`IAnemicModelRepository`/`IReadRepository` | анализатор QG106 | 🔴 | принцип #6 | применён |
| <a id="qg-107"></a>QG-107 | DomainServices зависит только от Domain + InternalContracts | csproj: нет ссылок Api/Application/Storage | 🔴 | skill |  |
| <a id="qg-108"></a>QG-108 | Нет мёртвого кода и невызываемых инфраструктурных обёрток | grep + граф вызовов | 🟠 | отклонение Chat |  |
| <a id="qg-109"></a>QG-109 | `AggregateProvider` инжектит только библиотечные зависимости | анализатор QG109 | 🔴 | статья 7 | применён |
| <a id="qg-110"></a>QG-110 | Команда использует `GetAggregateWithCompletionAsync` + `await completion` | анализатор QG110 | 🟠 | SeedWorks 0.7.0 | применён |
| <a id="qg-111"></a>QG-111 | Durable publish: `HandleAsync` ожидается до возврата `PublishAsync`, `completion` завершается после durable-записи | анализатор + regression | 🔴 | BE-145/148 | применён |
| <a id="qg-112"></a>QG-112 | В событийный конвейер допускается только `IPublishableAggregateResult`; `Success`/`WithWarnings` публикуемы, `Exception` — нет; cast/reflection для обхода запрещены | анализатор QG112 + типы публикации | 🔴 | владелец + @DR 2026-12-01 | применён в Analyzers.DomainServices 0.6.5 для доказуемых publish-обходов |

### Как надо: BusAdapter

```csharp
public async Task PublishAsync(IDomainEvent<IChat> domainEvent)
{
    await _eventBus.PublishAsync(domainEvent);
}
```

Сохранение выполняет отдельный durable-подписчик:

```csharp
public sealed class ChatEventStoreHandler : IAsyncDomainEventHandler<IChat>
{
    public async Task HandleAsync(IDomainEvent<IChat> domainEvent)
    {
        await _store.SaveEventAsync(ToEntry(domainEvent));
    }
}
```

### Как надо: публикуемый результат

Контракт SeedWorks 0.10.0:

```csharp
public interface IPublishableAggregateResult<TBC, TModel>
{
    IDomainEvent<TBC> Event { get; }
}
```

`AggregateResultSuccess` и `AggregateResultWithWarnings` реализуют его; `AggregateResultException` — нет. Публикация принимает только `IPublishableAggregateResult`, поэтому failed result нельзя передать в событийный конвейер без намеренного обхода типов.

Если observer получает базовый `AggregateResult`, сначала выполняется pattern matching; публикуется свойство именно publishable-переменной:

```csharp
public void OnNext(AggregateResult<IChat, IChatAnemicModel> result)
{
    if (result is IPublishableAggregateResult<IChat, IChatAnemicModel> publishable)
        _eventBus.Publish(publishable.Event);
}
```

QG112 semantic-распознаёт `IEventBusProducer.Publish/PublishAsync` и прослеживает прямой аргумент либо одноуровневую локальную инициализацию. Не выдаются диагностики вместо компилятора для несовместимого аргумента `Publish`, не проверяется HTTP mapping и не запрещается ручной `DomainEvent`, не связанный с `AggregateResult`.

Граница анализа: гарантированно ловятся `Event` непublishable static type, явный/`as`-cast (в том числе через локальную переменную), прямой `typeof(AggregateResult<...>).GetProperty("Event")` или `result.GetType().GetProperty("Event")`, а также ручной `DomainEvent`, в аргументах которого непосредственно используется `AggregateResult`. Сложный межпроцедурный data-flow, reflection через произвольные `Type`/`PropertyInfo` и косвенно вычисленные события не объявляются доказанными.

### Как не надо

```csharp
if (result.Result == DomainOperationResultEnum.Exception)
    await bus.PublishAsync(result.Event); // QG-112: failed result не публикуется
```

```csharp
// Все три конструкции — намеренный обход publishable-контракта (QG112).
bus.Publish(((IPublishableAggregateResult<IChat, IChatAnemicModel>)result).Event);
var property = result.GetType().GetProperty("Event");
bus.Publish((IDomainEvent<IChat>)property.GetValue(result));
bus.Publish(new DomainEvent<IChat>(result.BusinessOperationData /* остальные аргументы */));
```

```csharp
public void OnNext(IDomainEvent<IChat> domainEvent)
{
    _store.SaveEventAsync(ToEntry(domainEvent)); // QG-104: сохранение не в BusAdapter
    _eventBus.Publish(domainEvent);
}
```
