## 1. Домен (`{Context}.Domain`)

Доменный слой максимально чист: доменная модель, спецификации, SeedWorks и чистые BCL-типы. Зависимости от API, Application, Storage, DomainServices, DI-контейнеров, ORM, СУБД, файловой системы и сети запрещены.

| ID | Правило | Проверка | Север. | Источник | Статус |
|---|---|---|---|---|---|
| <a id="qg-001"></a>QG-001 | Domain зависит **только** от `DigiTFactory.Libraries.SeedWorks` | в csproj нет других `ProjectReference` и пакетов | 🔴 | принцип #1 | применён |
| <a id="qg-002"></a>QG-002 | Есть маркер контекста `I{Context} : IBoundedContext` | grep `interface I.* : IBoundedContext` | 🔴 | статья 7 |  |
| <a id="qg-003"></a>QG-003 | Есть `{Context}BoundedContextDescription : IBoundedContextDescription` с `ContextName`/`MicroserviceVersion` | grep `IBoundedContextDescription` | 🔴 | SeedWorks |  |
| <a id="qg-004"></a>QG-004 | Агрегат — **обычный класс**, реализующий `IAggregate<TBC>` (SeedWorks); без наследования metadata-driven `AbstractAggregate` | grep `AbstractAggregateFactory\|DynamicAggregateRoot\|: Aggregate<` в Domain → fail | 🔴 | BE-007 |  |
| <a id="qg-005"></a>QG-005 | У агрегата приватный конструктор + статическая фабрика `Create`/`CreateInstance` | grep `private Aggregate(` + `static .* Create` | 🔴 | статья 7 | применён |
| <a id="qg-006"></a>QG-006 | У агрегата **нет** публичных сеттеров/изменяемых полей | grep `public .* set` в Implementation → fail | 🔴 | статья 7 | применён |
| <a id="qg-007"></a>QG-007 | Бизнес-метод возвращает `AggregateResult<TBC, TAM>` | grep `AggregateResult<` в сигнатурах | 🔴 | статья 7 | применён |
| <a id="qg-008"></a>QG-008 | Бизнес-метод **не мутирует** состояние — порождает новую `AnemicModel` | grep мутаций в методе → fail | 🔴 | статья 7 |  |
| <a id="qg-009"></a>QG-009 | Результат несёт **старую и новую** модель через канонический `AggregateOperation<TBC>.Commit(old, new)`; old — состояние до команды, new — кандидат после команды с заполненными `Version`/`CommandName`/`SubjectName` | AST builder + анализатор перехода | 🔴 | владелец + @DR 2026-12-01 | API SeedWorks 0.10.0; анализатор ожидает |
| <a id="qg-010"></a>QG-010 | `I{Context}AnemicModel : IAnemicModel<I{Context}>` | grep `: IAnemicModel<` | 🔴 | SeedWorks | применён |
| <a id="qg-011"></a>QG-011 | `AnemicModel` иммутабельна (readonly-поля, без сеттеров) | grep `set;` в AnemicModel → fail | 🔴 | статья 7 | применён |
| <a id="qg-012"></a>QG-012 | Есть `DefaultAnemicModel` (пустая) с `Create(Guid id)` | grep `class DefaultAnemicModel` | 🔴 | статья 7 | применён |
| <a id="qg-013"></a>QG-013 | Корень агрегата реализует `IAggregateRoot<TBC>` | grep `: IAggregateRoot<` | 🔴 | SeedWorks | применён |
| <a id="qg-014"></a>QG-014 | Каждый VO реализует `IValueObject` | grep `: IValueObject` | 🔴 | SeedWorks | применён |
| <a id="qg-015"></a>QG-015 | VO: приватный конструктор + фабрика `CreateInstance`, без сеттеров | grep `private .*(` + `CreateInstance` | 🔴 | статья 7 | применён |
| <a id="qg-016"></a>QG-016 | Возможность выполнения команды — `IBusinessOperationValidator<TBC,TModel>`; корректность результата/перехода — `IBusinessOperationAssertion<TBC,TModel>`; обе получают old/new; бизнес-проверки вне спецификаций запрещены | анализатор QG016 + AST императивных обходов | 🔴 | владелец + @DR 2026-12-01 | частично |
| <a id="qg-017"></a>QG-017 | Стадии явны: `ValidateCommand<T>()+` или `WithoutCommandValidation()`; затем `ValidateState<T>()+` + `ToAggregateResult()` или `WithoutStateAssertions()`; полное отсутствие правил — `WithoutValidation()` | AST канонической грамматики builder | 🔴 | владелец + @DR 2026-12-01 | API SeedWorks 0.10.0; анализатор ожидает |
| <a id="qg-018"></a>QG-018 | `DomainResult` определяется бизнесом и **не зависит** от Validator/Assertion; обе могут дать `Exception` или `WithWarnings`; `Success` для отказавшей спецификации запрещён | анализатор QG018 + behavior-тесты агрегации результата | 🔴 | владелец + @DR 2026-12-01 | применён для декларации |
| <a id="qg-019"></a>QG-019 | State machine явно промоделирован и охраняется переходами через validator/assertion | матрица операция → правила + тесты переходов | 🔴 | статья 7 |  |
| <a id="qg-020"></a>QG-020 | Реализация модели — `internal` + `InternalsVisibleTo` (наружу — только абстракции) | анализатор QG020 | 🟠 | статья 7 | применён |
| <a id="qg-021"></a>QG-021 | Каждый **publishable** результат порождает ровно одно событие; `AggregateResultException` publishable-события не имеет | типы результата + behavior-тесты публикации | 🔴 | владелец + @DR 2026-12-01 | API SeedWorks 0.10.0 |
| <a id="qg-022"></a>QG-022 | Namespace: `{Context}.Domain` / `.Abstraction` / `.Implementation` / `.Specifications` | grep `namespace {Context}.Domain` | 🟡 | Chat/BC-Journal |  |
| <a id="qg-023"></a>QG-023 | `AggregateResult` создаётся только билдером; прямые конструкторы, собственные наследники и helper-методы, возвращающие результат в обход builder, запрещены | анализатор QG023 + закрытые конструкторы/наследование | 🔴 | владелец + @DR 2026-12-01 | анализатор ожидает |
| <a id="qg-024"></a>QG-024 | Спецификации чистые, stateless, с публичным беспараметрическим конструктором; без DI, mutable state, ORM/СУБД, I/O, сети и зависимостей других слоёв | анализатор QG024 | 🔴 | владелец + @DR 2026-12-01 | применён |
| <a id="qg-025"></a>QG-025 | Матрица «операция → спецификации» полна; дубль спецификации в одной стадии — ошибка, неиспользуемая доменная спецификация — warning; явные `Without...` не нарушение | анализатор QG025 + operation matrix | 🔴/🟡 | владелец + @DR 2026-12-01 | анализатор ожидает |

### Как надо: канонический результат операции

Ниже — API `AggregateOperation`, реализованный в SeedWorks 0.10.0. AST-анализаторы структуры builder выделяются отдельно и не считаются частью уже опубликованного Analyzers.Domain 0.7.0.

```csharp
return AggregateOperation<IChat>
    .Commit(_anemicModel, newModel)
    .ValidateCommand<IsNotAlreadyDequeuedValidator>()
    .ValidateCommand<IsSessionActiveValidator>()
    .ValidateState<OperatorAssignmentIsConsistentAssertion>()
    .ToAggregateResult();
```

Если команда всегда выполнима, но результат надо проверить:

```csharp
return AggregateOperation<IChat>
    .Commit(_anemicModel, newModel)
    .WithoutCommandValidation()
    .ValidateState<ResultingStateIsValidAssertion>()
    .ToAggregateResult();
```

Если отдельных постусловий нет:

```csharp
return AggregateOperation<IChat>
    .Commit(_anemicModel, newModel)
    .ValidateCommand<CommandCanBeExecutedValidator>()
    .WithoutStateAssertions();
```

Если правил нет вообще:

```csharp
return AggregateOperation<IChat>
    .Commit(_anemicModel, newModel)
    .WithoutValidation();
```

### Как надо: чистая спецификация

`Validator` и `Assertion` различают назначение проверки, а `DomainResult` — бизнес-следствие отказа.

```csharp
public sealed class SessionActiveValidator :
    IBusinessOperationValidator<IChat, IChatAnemicModel>
{
    public bool IsSatisfiedBy(BusinessOperationData<IChat, IChatAnemicModel> data)
        => data.Aggregate.Root != null;

    public string Reason => "Session is not active";

    public DomainOperationResultEnum DomainResult
        => DomainOperationResultEnum.Exception;
}
```

Warning у validator тоже законен:

```csharp
public DomainOperationResultEnum DomainResult
    => DomainOperationResultEnum.WithWarnings;
```

### Как не надо

Смешение домена с инфраструктурой — QG-024:

```csharp
public sealed class SomeAssertion : IBusinessOperationAssertion<IChat, IChatAnemicModel>
{
    private readonly DbContext _db;
    public SomeAssertion(DbContext db) => _db = db;
}
```

Файловая система в спецификации — тоже QG-024:

```csharp
public bool IsSatisfiedBy(BusinessOperationData<IChat, IChatAnemicModel> data)
    => File.ReadAllText("rules.txt").Length > 0;
```

`DomainResult.Success` у отказавшей спецификации — QG-018:

```csharp
public DomainOperationResultEnum DomainResult => DomainOperationResultEnum.Success;
```

Прямой Success в обход канонического builder — QG-023:

```csharp
return new AggregateResultSuccess<IChat, IChatAnemicModel>(data);
```
