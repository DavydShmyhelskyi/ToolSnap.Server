# Архітектура

Модульний моноліт (API) і два фонові сервіси над однією базою PostgreSQL. Чому саме так — [services.md](services.md).

## Процеси

```mermaid
flowchart LR
    phone["Застосунок Flutter<br/>локальна база + черга дій"]
    panel["Веб-панель<br/>React"]
    subgraph host["Одна машина, docker compose"]
        api["API<br/>ASP.NET Core"]
        notifications["Сервіс сповіщень"]
        detection["Сервіс розпізнавання"]
        db[("PostgreSQL")]
        files[["Том uploads:<br/>фото, квитанції"]]
    end
    fcm["Firebase Cloud Messaging"]
    gemini["Google Gemini"]
    mail["Пошта SMTP"]

    phone -- "POST /sync, REST" --> api
    panel -- "REST" --> api
    api --> db
    api --> files
    api -- "зміна пошти" --> mail
    api -- "порівняння фото" --> gemini
    notifications -- "черга notification_outbox" --> db
    notifications --> fcm
    fcm -- "push" --> phone
    detection -- "черга detection_jobs" --> db
    detection -- "лише читання" --> files
    detection --> gemini
```

Локально обидва фонові сервіси типово працюють усередині API (`BackgroundJobs:InProcess=true`).

## Шари коду

```mermaid
flowchart TD
    Api["Api<br/>контролери, DTO, фільтри доступу"] --> Infrastructure
    Api --> Detection
    Workers["Workers<br/>окремі процеси"] --> Infrastructure
    Workers --> Detection
    Detection["Detection<br/>Gemini, промпт, обробка черги"] --> Infrastructure
    Infrastructure["Infrastructure<br/>EF Core, міграції, сховище, Firebase"] --> Application
    Application["Application<br/>команди, правила, інтерфейси"] --> Domain["Domain<br/>сутності"]
```

## Шлях запиту

```mermaid
flowchart TD
    r["Запит"] --> limit["Обмеження частоти<br/>вхід, реєстрація, коди"]
    limit --> jwt["JWT і жива сесія в базі;<br/>роль у токені = роль у базі"]
    jwt --> mode["Презентація або доступ розробника:<br/>підміна компанії й ролі"]
    mode --> policy["Політика ролі"]
    policy --> filters["Фільтри: тимчасовий пароль, презентація,<br/>підписка, межі розробника, модуль"]
    filters --> action["Контролер"]
    action --> validation["Перевірка команди"]
    validation --> lock["Дії компанії — по черзі<br/>транзакція + блокування"]
    lock --> handler["Обробник"]
    handler --> ef["EF Core: фільтр компанії<br/>+ журнал змін для телефонів"]
```

- **Ізоляція компаній.** Компанія береться лише з токена. Глобальні фільтри EF Core додають її до кожного запиту; без компанії не видно
  нічого. Докладно — [multitenancy-design.md](multitenancy-design.md).
- **Одночасні дії.** Видача, повернення, передача, оренда, борг, зміна й оплата однієї компанії виконуються по черзі
  (`CompanyOperationBehaviour`): перевірка стану й запис — в одній транзакції під advisory-блокуванням PostgreSQL.
- **Помилки.** Команди повертають `Either`, відмова має код із [error-codes.json](error-codes.json), і клієнт показує її своєю мовою.
- **Хто що може викликати** — [api.md](api.md); перелік перевіряє тест `RouteAccessTests`.

Дані — [er-diagram.md](er-diagram.md), головні сценарії — [scenarios.md](scenarios.md).
