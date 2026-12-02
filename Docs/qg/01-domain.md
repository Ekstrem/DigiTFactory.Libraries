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
| <a id="qg-009"></a>QG-009 | Результат несёт **старую и новую** модель через канонический `AggregateOperation<TBC>.Commit(old, new)`; old — состояние до команды, new — кандидат после команды с заполненными `Version`/`CommandName`/`SubjectName` | AST builder + анализатор перехода | 🔴 | владелец + @DR 2026-12-01 | частично: QG017 требует Commit; анализ old/new-перехода не реализован |
| <a id="qg-010"></a>QG-010 | `I{Context}AnemicModel : IAnemicModel<I{Context}>` | grep `: IAnemicModel<` | 🔴 | SeedWorks | применён |
| <a id="qg-011"></a>QG-011 | `AnemicModel` иммутабельна (readonly-поля, без сеттеров) | grep `set;` в AnemicModel → fail | 🔴 | статья 7 | применён |
| <a id="qg-012"></a>QG-012 | Есть `DefaultAnemicModel` (пустая) с `Create(Guid id)` | grep `class DefaultAnemicModel` | 🔴 | статья 7 | применён |
| <a id="qg-013"></a>QG-013 | Корень агрегата реализует `IAggregateRoot<TBC>` | grep `: IAggregateRoot<` | 🔴 | SeedWorks | применён |
| <a id="qg-014"></a>QG-014 | Каждый VO реализует `IValueObject` | grep `: IValueObject` | 🔴 | SeedWorks | применён |
| <a id="qg-015"></a>QG-015 | VO: приватный конструктор + фабрика `CreateInstance`, без сеттеров | grep `private .*(` + `CreateInstance` | 🔴 | статья 7 | применён |
| <a id="qg-016"></a>QG-016 | Возможность выполнения команды — `IBusinessOperationValidator<TBC,TModel>`; корректность результата/перехода — `IBusinessOperationAssertion<TBC,TModel>`; обе получают old/new; бизнес-проверки вне спецификаций запрещены | анализатор QG016 + AST императивных обходов | 🔴 | владелец + @DR 2026-12-01 | частично |
| <a id="qg-017"></a>QG-017 | Стадии явны: `ValidateCommand<T>()+` или input-aware `ValidateCommand(instance)`; либо `WithoutCommandValidation()`; затем `ValidateState<T>()+` + `ToAggregateResult()` или `WithoutStateAssertions()`; полное отсутствие правил — `WithoutValidation()`; применяется только к реальному агрегату, не к Notifier/decorator | Roslyn semantic-анализ канонической грамматики builder + scope агрегата | 🔴 | владелец + @DR 2026-12-01 | API SeedWorks 0.10.x; анализатор 0.8.2 |
| <a id="qg-018"></a>QG-018 | `DomainResult` определяется бизнесом и **не зависит** от Validator/Assertion; обе могут дать `Exception` или `WithWarnings`; `Success` для отказавшей спецификации запрещён | анализатор QG018 + behavior-тесты агрегации результата | 🔴 | владелец + @DR 2026-12-01 | применён для декларации |
| <a id="qg-019"></a>QG-019 | State machine явно промоделирован и охраняется переходами через validator/assertion | матрица операция → правила + тесты переходов | 🔴 | статья 7 |  |
| <a id="qg-020"></a>QG-020 | Реализация модели — `internal` + `InternalsVisibleTo` (наружу — только абстракции) | анализатор QG020 | 🟠 | статья 7 | применён |
| <a id="qg-021"></a>QG-021 | Каждый **publishable** результат порождает ровно одно событие; `AggregateResultException` publishable-события не имеет | типы результата + behavior-тесты публикации | 🔴 | владелец + @DR 2026-12-01 | API SeedWorks 0.10.0 |
| <a id="qg-022"></a>QG-022 | Namespace: `{Context}.Domain` / `.Abstraction` / `.Implementation` / `.Specifications` | grep `namespace {Context}.Domain` | 🟡 | Chat/BC-Journal |  |
| <a id="qg-023"></a>QG-023 | `AggregateResult` создаётся только билдером; прямые конструкторы, собственные наследники и helper-методы, возвращающие результат в обход builder, запрещены; pass-through Notifier/decorator не создаёт результат и не входит в helper-scope | анализатор QG023 + закрытые конструкторы/наследование | 🔴 | владелец + @DR 2026-12-01 | анализатор 0.8.2 |
| <a id="qg-024"></a>QG-024 | Спецификации чистые и без инфраструктуры; stateless — предпочтительны, input-aware command validator может иметь конструктор только с `IValueObject`-параметрами и readonly VO-полями; assertions остаются type-only | анализатор QG024 | 🔴 | владелец + @DR 2026-12-01 | применён; VO-input 0.8.1 |
| <a id="qg-025"></a>QG-025 | Матрица «операция → спецификации» полна; дубль спецификации в одной стадии — ошибка, неиспользуемая доменная спецификация — warning; явные `Without...` не нарушение | анализатор QG025 + operation matrix | 🔴/🟡 | владелец + @DR 2026-12-01 | частично в 0.8.0: duplicates + matrix; unused warning не реализован из-за недоказуемой reachability |

### Как надо: канонический результат операции

Ниже — API `AggregateOperation`, реализованный в SeedWorks 0.10.0. Семантические анализаторы структуры builder входят в Analyzers.Domain 0.8.0.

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

QG017 проверяет **непосредственную fluent-цепочку** в каждом возвращаемом выражении метода, чей return type семантически является `AggregateResult<,>` или его наследником. Это намеренная граница: разнесение цепочки по locals и передача builder через helper не раскрываются как каноническая операция; бизнес-метод должен явно показать `Commit`, стадии и терминатор. Если выражение ещё имеет builder-тип и `return` уже не компилируется, QG017 не дублирует CS0029/CS0266.

Нарушения, которые компилятор сам по типам не запрещает:

```csharp
// Нет явной command-стадии.
return AggregateOperation<IChat>.Commit(oldModel, newModel)
    .ValidateState<ResultingStateIsValidAssertion>()
    .ToAggregateResult();

// ToAggregateResult без assertions: нужен WithoutStateAssertions.
return AggregateOperation<IChat>.Commit(oldModel, newModel)
    .WithoutCommandValidation()
    .ToAggregateResult();

// Helper не может скрыть отсутствующий ToAggregateResult/WithoutStateAssertions.
return Finish(AggregateOperation<IChat>.Commit(oldModel, newModel)
    .ValidateCommand<CommandCanBeExecutedValidator>()
    .ValidateState<ResultingStateIsValidAssertion>());
```

### QG025: детерминированная матрица и граница unused-анализа

QG025 анализирует максимальные прямые fluent-цепочки, у которых semantic-корень — `AggregateOperation<TBC>.Commit`. Generic-аргументы сравниваются как `ITypeSymbol` через `SymbolEqualityComparer`: дубль в command- и дубль в state-стадии являются ошибками, а один тип в двух разных стадиях разрешён. Диагностика содержит матрицу в стабильном формате:

```text
{ Operation = ProbeAggregate.Handle(), Chain = Commit -> ValidateCommand<FirstCommandValidator> -> ValidateCommand<FirstCommandValidator> -> WithoutStateAssertions, CommandSpecs = [FirstCommandValidator, FirstCommandValidator], StateSpecs = [] }
```

`Chain` сохраняет порядок вызовов и явные `WithoutCommandValidation`, `WithoutStateAssertions`, `WithoutValidation`; сами эти маркеры нарушением не являются. `CommandSpecs` и `StateSpecs` выводятся в порядке регистрации.

**Не реализовано:** warning о неиспользуемой спецификации и утверждение о полноте матрицы для операций, разнесённых по helpers/locals или собранных в другой сборке. Public-спецификация может вызываться через reflection, DI или внешним потребителем, а локального поиска недостаточно для доказательства неиспользуемости. Анализатор не выдаёт спекулятивные warning вместо reachability-анализа.

### Scope: реальный агрегат, а не Notifier/decorator

QG-017/023 не требуют `AggregateOperation` у `DomainEventNotifier`/Notifier. Decorator только
передаёт уже вычисленный результат наблюдателям; повторный builder означал бы второе вычисление и риск
двойной публикации. При этом decorator не освобождён от запрета прямого `new AggregateResult...`: если он
создаёт новый результат вместо pass-through, QG-023 остаётся ошибкой.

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

### Как надо: input-aware command validator с секретным входом

Проверка, зависящая от состояния агрегата (например PBKDF2-хеш текущего PIN), остаётся доменной.
Сырой вход не добавляется в old/new модель, `Invariants`, `GetValueObjects`, событие или логи. Он передаётся
только как неизменяемый VO экземпляру command validator (SeedWorks 0.10.1):

```csharp
public sealed class CurrentPinCandidate : IValueObject
{
    private CurrentPinCandidate(string value) => Value = value;
    public string Value { get; }
    public static CurrentPinCandidate CreateInstance(string value) => new(value);
}

public sealed class CurrentPinMatchesValidator :
    IBusinessOperationValidator<IPrivacy, IPrivacyAnemicModel>
{
    private readonly CurrentPinCandidate _candidate;
    public CurrentPinMatchesValidator(CurrentPinCandidate candidate) => _candidate = candidate;

    public bool IsSatisfiedBy(BusinessOperationData<IPrivacy, IPrivacyAnemicModel> data)
        => PinHash.Verify(_candidate.Value, data.Aggregate.Root.Pin);

    public string Reason => "Current PIN is invalid";
    public DomainOperationResultEnum DomainResult => DomainOperationResultEnum.Exception;
}

return AggregateOperation<IPrivacy>
    .Commit(oldModel, newModel)
    .ValidateCommand(new CurrentPinMatchesValidator(CurrentPinCandidate.CreateInstance(rawPin)))
    .WithoutStateAssertions();
```

Такой вход разрешён только command validators. Assertions используют старую/новую модель и остаются
type-only. `FailedSpecification(string)` и любые инфраструктурные параметры этим правилом не разрешаются.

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

Helper-фабрика, просто передающая готовый результат, тоже нарушает QG023 — legacy-код исключением не является:

```csharp
public static AggregateResult<IChat, IChatAnemicModel> FromExisting(
    AggregateResult<IChat, IChatAnemicModel> result) => result;
```

QG023 разрешает результат только из semantic-распознанной цепочки `AggregateOperation`. Собственные наследники и прямые `new AggregateResultSuccess/Exception/WithWarnings` запрещены; порядок стадий внутри builder дополнительно проверяет QG017.
