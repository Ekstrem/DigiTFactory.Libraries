## 7. Сквозные правила (cross-cutting)

| ID | Правило | Проверка | Север. | Источник | Статус |
|---|---|---|---|---|---|
| <a id="qg-601"></a>QG-601 | Полная трассировка: Handled Command → endpoint → MediatR command → aggregate method → event → changed VO → MV → Query DTO | сверка канвасов/кода + solution test/source generator | 🔴 | принцип #4 | шаблон |
| <a id="qg-602"></a>QG-602 | Нет metadata-driven `AbstractAggregate` (`DynamicAggregateRoot`/`AbstractAggregateFactory`/…) и generic `Aggregate<TBC>`; `IAggregate<TBC>` разрешён | grep `AbstractAggregateFactory\|DynamicAggregateRoot\|: Aggregate<` по всему решению → fail | 🔴 | BE-007 (без AbstractAggregate) | применён |
| <a id="qg-603"></a>QG-603 | Нет `NotImplementedException` в продуктовом коде (нет заглушек) | grep `NotImplementedException` → fail | 🔴 | отклонение Cart | применён |
| <a id="qg-604"></a>QG-604 | Сборка зелёная (`dotnet build`) + тесты зелёные (`dotnet test`) | CI-шаг | 🔴 | принцип #5 |  |
| <a id="qg-605"></a>QG-605 | Тесты домена: happy-path **каждого** метода + провал **каждого** инварианта + порядок (state machine) | покрытие в Domain.Tests | 🔴 | skill |  |
| <a id="qg-606"></a>QG-606 | Событие — источник истины: состояние восстанавливается из событий (ES), а не mutable-таблица | наличие event store + `GetById` replay | 🟠 | статья 10 |  |
| <a id="qg-607"></a>QG-607 | Агрегат — точка согласованности: инварианты только в агрегате, не в контроллере/хендлере | grep валидации вне Domain → fail | 🔴 | статья 10 |  |
| <a id="qg-608"></a>QG-608 | Нет дублей инфраструктурных интерфейсов (один `I{Context}AggregateProvider`, без `IRepository`+`IChatAggregateRepository`+…) | grep дублей интерфейсов | 🟡 | отклонение Chat |  |
| <a id="qg-609"></a>QG-609 | `HttpClient` создаётся только через `IHttpClientFactory`/`AddHttpClient`, не `new HttpClient()` | анализатор QG609 | 🔴 | статья «IHttpClientFactory» | применён |
| <a id="qg-610"></a>QG-610 | EF-подключение устойчиво: `UseNpgsql`/`UseSqlServer` с `EnableRetryOnFailure` | анализатор QG610 | 🔴 | статья «EF SQL connections» | применён |
| <a id="qg-611"></a>QG-611 | `AddHttpClient` несёт политику отказоустойчивости (retry/circuit-breaker) | анализатор QG611 | 🟠 | статья «Polly» | применён |
| <a id="qg-612"></a>QG-612 | Нет sync-over-async (`.Result`/`.Wait()`/`.GetAwaiter().GetResult()`) | анализатор QG612 | 🔴 | статья «partial failure» | применён |
| <a id="qg-613"></a>QG-613 | Нет самописного retry (цикл + `Sleep`/`Delay`) — только Polly | анализатор QG613 | 🟠 | статья «retry+backoff» | применён |
| <a id="qg-614"></a>QG-614 | Health-checks: `AddHealthChecks` + `MapHealthChecks`/`UseHealthChecks` | анализатор QG614 | 🟠 | статья «monitor app health» | применён |
| <a id="qg-615"></a>QG-615 | Один public/internal top-level named type на файл; имя файла — `TypeName.cs`; generated code исключён | анализатор QG615 | 🔴 | Journal `JournalQueries.cs` (XDiary 79887e846) | применён |
| <a id="qg-616"></a>QG-616 | Метод с материализованной коллекцией принимает `IReadOnlyCollection<T>`/`IReadOnlyList<T>`; `ToList` — на границе вызова | semantic-анализатор QG616 | 🔴 | Journal `ResolveNamesAsync` (XDiary 79887e846) | применён |
| <a id="qg-617"></a>QG-617 | Не-analyzer пакет не содержит `analyzers/**`; QG подключаются явными `Analyzers.* PackageReference`, а не через DLL внутри SeedWorks/Storage | `tools/check_library_package.py` в pack/publish CI | 🔴 | подмена версии QG через SeedWorks 0.10.1 | применён |
| <a id="qg-618"></a>QG-618 | Один микросервис = один ограниченный контекст; обязательные слои `{Context}.{Api, Application, Domain, DomainServices, InternalContracts, Storage, Domain.Tests, IntegrationTests}` присутствуют | `structure.yaml` + `check_structure.py` (исполняемая копия в корне сервиса) | 🔴 | решение владельца 2026-12-13 | шаблон |
| <a id="qg-619"></a>QG-619 | Маркер `I{Context} : IBoundedContext` соответствует `BC-{Context}/src/{Context}.*`; имя маркера и каталог/assembly не расходятся | анализатор QG619 в `Analyzers.Master` | 🔴 | решение владельца 2026-12-13 | master 0.1.0 |
| <a id="qg-701"></a>QG-701 | Имя теста — `Method_When_Should` (виден бизнес-метод и сценарий) | анализатор QG701 | 🟡 | отклонение Journal | применён |
| <a id="qg-702"></a>QG-702 | Каждый бизнес-метод агрегата и каждый инвариант покрыт тестом (happy + отказ); `*.Domain.Tests` обязан содержать оба coverage-gate | `AggregateCoverage.Verify<T>()` + `VerifyInvariants()` + анализатор QG702 | 🔴 | отклонение Journal | применён |
| <a id="qg-704"></a>QG-704 | Реально выполняемый full lifecycle: Manual + Garmin, Command → Event Store → replay → projection → Query на настоящей СУБД | CI/integration gate | 🔴 | ACO5.5 reference | шаблон |
| <a id="qg-705"></a>QG-705 | Событие имеет ID записи и однозначную новую версию; первая фабрика не даёт `Guid.Empty`; новая версия = `Command.Version`, acted-on версия сохраняется | contract test | 🔴 | ACO5.5 reference + QG-312 | шаблон |
| <a id="qg-706"></a>QG-706 | Service-owned `BC-{Context}/src/{Context}.IntegrationTests`: self-hosted API suite, каждый command/query endpoint — happy + негатив; consumer contract/E2E вне scope | анализатор QG706 (WebApplicationFactory + канонический путь BC) | 🔴 | сравнение тестов BE (DS/ACO) | применён; scope 0.3.4 |
| <a id="qg-707"></a>QG-707 | Service-owned `BC-{Context}/src/{Context}.IntegrationTests`: проекции владельца — идемпотентность, rebuild == incremental, stale/version-conflict; consumer contract/E2E без своей проекции вне scope | анализатор QG707 + `ProjectionCoverage.Verify*` + канонический путь BC | 🔴 | сравнение тестов BE (DS/ACO) | применён; scope 0.3.4 |
| <a id="qg-708"></a>QG-708 | Миграции накатываются на чистую БД + read-model материализуется на реальном PostgreSQL (Testcontainers/`XDIARY_TEST_POSTGRES`), не только InMemory | integration gate: `Migrate()` на свежей БД + сквозная проверка read model | 🔴 | BE-118/151 | шаблон |
| <a id="qg-709"></a>QG-709 | Soft delete: проекция выставляет `DeletedAt` (идемпотентно), List/GetById фильтруют `DeletedAt is null`; история остаётся разрешимой (HistoryStaysResolvable) | contract test + regression | 🔴 | BE-147 + Journal soft-delete | шаблон |

### Как не надо: несколько top-level типов в одном файле (QG-615)

```csharp
// JournalQueries.cs — две независимые единицы в одном файле.
public sealed record ListRecordsQuery(Guid ClientId);
public sealed class ListRecordsHandler { }
```

### Как надо: один top-level тип на файл (QG-615)

```csharp
// ListRecordsQuery.cs
public sealed record ListRecordsQuery(Guid ClientId);
```

```csharp
// ListRecordsHandler.cs
public sealed class ListRecordsHandler { }
```

Правило одинаково относится к `public` и `internal` классам, record class/record struct, struct,
interface и enum. Для нескольких типов диагностика выдаётся детерминированно в порядке исходника и
называет целевой `TypeName.cs`; неверное имя файла одиночного типа тоже является нарушением.
Вложенные private-типы и top-level `file`-implementation types разрешены и не учитываются.
Generated code не анализируется. Для `partial` разрешены companion-имена вроде `TypeName.Designer.cs`:
проверка имени файла отключена, но размещать несколько разных top-level типов в одном partial-файле
по-прежнему нельзя.

### Как не надо: скрытая материализация внутри helper (QG-616)

```csharp
public static async Task ResolveNamesAsync(
    IEnumerable<JournalReadModel> models,
    IReadRepository<IJournal, PartnersDirectoryReadModel> dir,
    CancellationToken ct)
{
    var list = models.ToList();
    if (list.Count == 0) return;

    var directory = await dir.GetAllAsync(new Paging(1, int.MaxValue), ct);
    var byId = directory.ToDictionary(x => x.PartnerId, x => x.Name);
    foreach (var model in list)
    {
        model.PartnersNames = ResolveNames(model, byId);
    }
}
```

`Count` и `foreach` показывают, что контракту нужна уже материализованная коллекция, хотя сигнатура
обещает принять любой ленивый `IEnumerable<T>`.

### Как надо: материализованный контракт и `ToList` на границе (QG-616)

```csharp
public static async Task ResolveNamesAsync(
    IReadOnlyCollection<JournalReadModel> models,
    IReadRepository<IJournal, PartnersDirectoryReadModel> dir,
    CancellationToken ct)
{
    if (models.Count == 0) return;

    var directory = await dir.GetAllAsync(new Paging(1, int.MaxValue), ct);
    var byId = directory.ToDictionary(x => x.PartnerId, x => x.Name);
    foreach (var model in models)
    {
        model.PartnersNames = ResolveNames(model, byId);
    }
}
```

Материализация LINQ остаётся в вызывающем коде, до первого `await` helper:

```csharp
var result = q.ToList(); // один раз материализуем deferred LINQ на границе вызова
await JournalQueryHelper.ResolveNamesAsync(result, _dir, ct);
return result;
```

Такой `ToList` **не запрещён и не удаляется**: он по-прежнему выполняется до `await`, поэтому deferred-
источник материализуется один раз и не будет повторно перечислен после асинхронного ожидания. Helper
явно объявляет потребность в `Count` и повторном обходе через `IReadOnlyCollection<T>`; `List<T>` и
массивы уже реализуют этот интерфейс. При необходимости индексации используйте `IReadOnlyList<T>`.

QG616 срабатывает только на доказанный semantic-паттерн: параметр имеет именно
`System.Collections.Generic.IEnumerable<T>`, результат прямого `parameter.ToList()` сохранён в локальную
переменную и используется через `Count`/`Length`/indexer/`foreach` либо в нескольких LINQ-проходах.
Ленивый однопроходный pipeline, `ToList` в аргументе на границе вызова, возвращаемый snapshot без таких
использований и осознанная изменяемая копия (`Add`/`Remove`/`Sort` и т.п.) не диагностируются. Правило
намеренно не отслеживает alias-цепочки, поля и косвенную материализацию — это не общий запрет
`AsEnumerable`/`ToList`.

### Как надо: scope QG-706/707 принадлежит владельцу сервиса

`Journal.IntegrationTests` обязан доказывать API-suite Journal и поведение собственных проекций.
Service-owned сборка определяется структурно, а не списком имён: имя должно быть
`{Context}.IntegrationTests`, а её путь — `BC-{Context}/src/{Context}.IntegrationTests`. Поэтому
`AnalyticsPrivacy`, `PartnersCatalog`, `SomaticDaily`, `PortabilityGateway` и другие пары не входят в scope,
независимо от выбранного имени.
`ContractClientJournal.IntegrationTests` проверяет только потребляемый контракт, а `E2E.IntegrationTests` —
сквозной сценарий: они не получают тривиальные `WebApplicationFactory`/`Verify*` ради зелёного и не
подавляют правила. Consumer `*.ApiTests` также не входит в scope этих двух анализаторов.

Если consumer-contract поднимает реальный WAF провайдера, это допустимо, но не означает обязанность
покрывать все endpoints или чужую проекцию. Для ранних model-less ошибок входа не создаются доменные
`AggregateResult`/`BusinessOperationData(default, default)`; используется request validation с HTTP 400.

### Как надо: граница пакета и анализаторов (QG-617)

```xml
<!-- В SeedWorks.csproj / CommandRepository.Postgres.csproj нет None Pack=...Analyzers.*.dll -->
<PackageReference Include="DigiTFactory.Libraries.Analyzers.Domain" Version="0.8.2" PrivateAssets="all" />
<PackageReference Include="DigiTFactory.Libraries.Analyzers.DomainServices" Version="0.6.5" PrivateAssets="all" />
```

Пакет библиотеки содержит только собственную DLL; QG подключаются явно и версионируются независимо.
`python3 tools/check_library_package.py "bin/nupkgs/*.nupkg"` падает, если в nupkg появился `analyzers/**`.

### Как надо: маркер контекста соответствует микросервису (QG-619)

```csharp
// 6-msa/BC-Journal/src/Journal.Domain/IJournal.cs
public interface IJournal : IBoundedContext { }
```

Для `BC-{Context}/src/{Context}.*` маркер обязан называться `I{Context}`: `BC-Journal` → `IJournal`,
`BC-Privacy` → `IPrivacy`. Если проект перенесли в другой `BC-*` или переименовали assembly,
маркер не должен молча остаться прежним. QG-619 проверяется `Analyzers.Master`; QG-618
(все слои и один контекст) остаётся solution/CI-гейтом `structure.yaml`.

### Как надо: async

```csharp
public async Task HandleAsync(IDomainEvent<IChat> domainEvent)
{
    await store.SaveEventAsync(ToEntry(domainEvent));
}
```

Не используйте `.Result`, `.Wait()` или `.GetAwaiter().GetResult()` (QG-612).

### Как надо: имя теста

```csharp
[Fact]
public void Delete_WhenRecordIsCompleted_ShouldMarkRecordDeleted()
```

Имя содержит метод, условие и ожидаемый результат (QG-701).
