# Тести

| Набір | Що перевіряє | Як запустити |
|---|---|---|
| `tests/ToolSnap.UnitTests` | правила боргу без бази | `dotnet test tests/ToolSnap.UnitTests` |
| `tests/ToolSnap.IntegrationTests` | API, база, права, ізоляція компаній, черги | окрема база, див. [README](../README.md#тести) |

## Mutation testing

Покриття показує, що рядок виконувався, але не що його перевірено. [Stryker.NET](https://stryker-mutator.io) навмисно
псує правило і дивиться, чи впаде хоч один тест. Мутант, який вижив, — це помилка, якої тести не помітять.

```bash
dotnet tool restore
cd tests/ToolSnap.UnitTests
dotnet stryker
```

Перевіряємо лише правила боргу (`ToolLiability`, `ToolLiabilityClaim`): помилка в них — це гроші людини. Запуск триває
близько 30 секунд, у CI його немає; запускайте після зміни цих правил. Поріг — 90 %.

Перший запуск, 2026-12-24: 88,9 %. Вижили мутанти у `IsOpen` та `IsDebt`, тобто саме в означенні боргу; після
додаткових перевірок — 100 %.
