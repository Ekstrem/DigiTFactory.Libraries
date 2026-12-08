## 5. API (`{Context}.Api`)

| ID | Правило | Проверка | Север. | Источник | Статус |
|---|---|---|---|---|---|
| <a id="qg-401"></a>QG-401 | Все мутирующие операции — **POST** (без PUT/DELETE) | grep `[HttpPut]`/`[HttpDelete]` → fail | 🔴 | статья 7 | спорный |
| <a id="qg-402"></a>QG-402 | Маршрут `/api/v1/{context}/{resource}/{id}/{action}` | grep `[Route("api/v1/` | 🟡 | Chat |  |
| <a id="qg-403"></a>QG-403 | Действие контроллера = один `IMediator.Send(command)` | grep `_mediator.Send` | 🔴 | skill |  |
| <a id="qg-404"></a>QG-404 | `Program.cs` использует библиотечные extensions (`AddEventStore*`, `AddEventBus*`, `AddReadStore*`) | grep `AddEventStore`/`AddEventBus`/`AddReadStore` | 🔴 | принцип #6 |  |
| <a id="qg-405"></a>QG-405 | Шина — библиотечная; **нет** MassTransit/RabbitMQ | grep `MassTransit` → fail | 🔴 | принцип #6 |  |
| <a id="qg-406"></a>QG-406 | Подписка проекции на шину: `IEventBus.Subscribe<TBC>(handler)` | grep `.Subscribe<` | 🔴 | skill |  |
| <a id="qg-407"></a>QG-407 | HTTP-статусы: `200` (Success/Warnings), `400` (Exception), `404`, `401` | сверка контроллера | 🟠 | command-api ref |  |
| <a id="qg-408"></a>QG-408 | JWT-авторизация + health check (`/health`) | grep `AddAuthentication(JwtBearer` + `AddHealthChecks` | 🟠 | BC-Journal |  |
| <a id="qg-409"></a>QG-409 | `DeploymentRole` условная регистрация (Command/Event/Query/All) | grep `DeploymentRole` | 🟠 | статья 10 |  |
| <a id="qg-410"></a>QG-410 | Контроллеры — `CommandController` и `QueryController`; `/api/command` (POST/PUT/DELETE) и `/api/query` (GET); дополнительные контроллеры только `Internal*Controller` | анализатор QG410 | 🔴 | решение владельца 2026-12-08; CEQRS load balancing | анализатор 0.1.0; regression 100/100 |

### Как надо: CommandController + QueryController

```csharp
// Команды — POST/PUT/DELETE
[ApiController]
[Route("api/command")]
public class CommandController : ControllerBase
{
    [HttpPost("journal/entry")]
    public async Task<IActionResult> CreateEntry(..., IMediator mediator) =>
        await mediator.Send(command) switch { ... };
}

// Запросы — GET
[ApiController]
[Route("api/query")]
public class QueryController : ControllerBase
{
    [HttpGet("journal/entries")]
    public async Task<IActionResult> GetEntries(..., IMediator mediator) =>
        Ok(await mediator.Send(query));
}
```

Разделение на Command/Query — это не косметика, а инфраструктурное решение: `/api/command` можно направить на write-ноды, `/api/query` — на read-реплики, без разбора тела запроса на уровне балансировщика. Внутренние контроллеры (`Internal*Controller`) сохраняют прежний нейминг.

### Как надо: HTTP-результат

```csharp
return result.Result switch
{
    DomainOperationResultEnum.Success => Ok(result),
    DomainOperationResultEnum.WithWarnings => Ok(result),
    DomainOperationResultEnum.Exception => BadRequest(result.Reason),
    _ => BadRequest()
};
```

Success и WithWarnings дают 200; Exception — 400 с содержательной причиной. Валидация остаётся в домене, контроллер только маппит результат.
