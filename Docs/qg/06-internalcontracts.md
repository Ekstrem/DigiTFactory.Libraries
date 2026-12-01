## 6. Внутренние контракты (`{Context}.InternalContracts`)

| ID | Правило | Проверка | Север. | Источник | Статус |
|---|---|---|---|---|---|
| <a id="qg-501"></a>QG-501 | Read-модели и контракты событий живут в InternalContracts | grep `IReadModel`/`ReadModel` в InternalContracts | 🟠 | Chat/BC-Journal |  |
| <a id="qg-502"></a>QG-502 | InternalContracts не зависит от Api/Application/Storage | csproj: нет этих ссылок | 🔴 | skill (граф) |  |

### Как надо

InternalContracts содержит только контрактные DTO/read models и минимальные библиотечные абстракции. В его `.csproj` не должно быть `ProjectReference` на `*.Api`, `*.Application`, `*.Storage` или `*.DomainServices`; направление зависимости всегда от инфраструктуры к контрактам, не наоборот.
