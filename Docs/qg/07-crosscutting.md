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
| <a id="qg-701"></a>QG-701 | Имя теста — `Method_When_Should` (виден бизнес-метод и сценарий) | анализатор QG701 | 🟡 | отклонение Journal | применён |
| <a id="qg-702"></a>QG-702 | Каждый бизнес-метод агрегата и каждый инвариант покрыт тестом (happy + отказ); `*.Domain.Tests` обязан содержать оба coverage-gate | `AggregateCoverage.Verify<T>()` + `VerifyInvariants()` + анализатор QG702 | 🔴 | отклонение Journal | применён |
| <a id="qg-704"></a>QG-704 | Реально выполняемый full lifecycle: Manual + Garmin, Command → Event Store → replay → projection → Query на настоящей СУБД | CI/integration gate | 🔴 | ACO5.5 reference | шаблон |
| <a id="qg-705"></a>QG-705 | Событие имеет ID записи и однозначную новую версию; первая фабрика не даёт `Guid.Empty`; новая версия = `Command.Version`, acted-on версия сохраняется | contract test | 🔴 | ACO5.5 reference + QG-312 | шаблон |
| <a id="qg-706"></a>QG-706 | Self-hosted API suite: каждый command/query endpoint — happy + негатив (401/403/405/malformed token/JSON); owner только из token; чужие записи не видны | анализатор QG706 (наличие WebApplicationFactory) | 🔴 | сравнение тестов BE (DS/ACO) | применён |
| <a id="qg-707"></a>QG-707 | Проекции: идемпотентность (повторная доставка), rebuild == incremental, stale/version-conflict не меняет MV | анализатор QG707 + `ProjectionCoverage.Verify*` | 🔴 | сравнение тестов BE (DS/ACO) | применён |
| <a id="qg-708"></a>QG-708 | Миграции накатываются на чистую БД + read-model материализуется на реальном PostgreSQL (Testcontainers/`XDIARY_TEST_POSTGRES`), не только InMemory | integration gate: `Migrate()` на свежей БД + сквозная проверка read model | 🔴 | BE-118/151 | шаблон |
| <a id="qg-709"></a>QG-709 | Soft delete: проекция выставляет `DeletedAt` (идемпотентно), List/GetById фильтруют `DeletedAt is null`; история остаётся разрешимой (HistoryStaysResolvable) | contract test + regression | 🔴 | BE-147 + Journal soft-delete | шаблон |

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
