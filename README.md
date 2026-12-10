# ToolSnap — серверна частина (API)

ToolSnap — система обліку інструментів і техніки для підприємства: видача й повернення
інструменту з фотофіксацією, розпізнавання за фото (Google Gemini), історія дій, геолокація,
облік автопарку (техніка, причепи, пальне, обслуговування), кілька компаній в одній системі,
синхронізація для роботи без зв'язку.

Це серверний репозиторій. Клієнти:

- веб-панель адміністратора — репозиторій `ToolSnap.AdminReact`;
- мобільний застосунок на Flutter — репозиторій `ToolSnap.Flutter`.

## Скріншоти

> Додайте знімки екрана в `docs/screenshots/` і підключіть їх тут.

| Огляд (панель) | Імпорт з Excel | Застосунок: видача інструменту |
|---|---|---|
| _скріншот_ | _скріншот_ | _скріншот_ |

## Можливості

- вхід за email, телефоном чи іменем; окремі сесії для кожного пристрою; вхід у панель за кодом із телефону;
- ролі (власник, адміністратор, працівник, розробник застосунку) та ізоляція даних між компаніями;
- підписка компанії з обмеженим режимом після завершення;
- видача, повернення, передача інструменту, пошкодження, відповідальність, оцінка вартості;
- розпізнавання інструменту на фото (Gemini);
- модуль техніки: автомобілі, спецтехніка, причепи, пальне, обслуговування, документи;
- статистика в «Огляді», імпорт даних з Excel;
- push-сповіщення (Firebase), синхронізація для роботи без зв'язку.

## Технології

ASP.NET Core 10, Clean Architecture + CQRS (MediatR), FluentValidation, Entity Framework Core 10,
PostgreSQL, LanguageExt (`Either`/`Option`), JWT, Swagger/OpenAPI, Firebase Admin SDK.

## Архітектура

Основний API — **модульний моноліт**: користувачі, інструменти, техніка, синхронізація й
модулі компанії змінюються разом, ділять транзакції та одну модель даних. Розділяти їх
означало б розподілені транзакції без жодної користі.

Окремими процесами (.NET Worker Service) виносяться лише дві частини, які працюють довго,
залежать від зовнішнього платного чи ненадійного сервісу і не потрібні для відповіді
користувачу «тут і зараз»:

- **сервіс сповіщень** — читає чергу `notification_outbox` (шаблон Transactional Outbox),
  надсилає push через Firebase і повторює невдалі спроби;
- **сервіс розпізнавання** — бере завдання з черги, звертається до Gemini, зберігає
  результат, обмежує частоту запитів до платного API і має денний ліміт на компанію.

Вони спілкуються з API через таблиці-черги в тій самій PostgreSQL (`FOR UPDATE SKIP LOCKED`),
без брокера повідомлень: transactional outbox однаково потрібен, а брокер лише додав би ще
одну ланку. Кожен процес отримує лише свої секрети й може падати, перезапускатися й
оновлюватись, не зачіпаючи API. Це не мікросервіси з власними базами, а два фонові процеси
над спільною базою; міграції робить лише API.

План, контракти, порівняння черг і ризики — [docs/services.md](docs/services.md). Поки план
не реалізовано, обидві частини працюють усередині API.

## Швидкий старт

1. Встановіть .NET SDK 10 і Docker.
2. Запустіть PostgreSQL:

```bash
docker run --name toolsnap-db \
  -e POSTGRES_PASSWORD=<ваш пароль> \
  -e POSTGRES_USER=postgres \
  -e POSTGRES_DB=toolsnap-db \
  -p 5432:5432 \
  -d postgres:17
```

3. Задайте секрети розробки (розділ нижче) і запустіть API:

```bash
dotnet restore
dotnet run --project src/Api --launch-profile https
```

Міграції застосовуються самі під час старту. Swagger UI: https://localhost:7062/swagger

## 🔐 Секрети для розробки

У `appsettings*.json` значення секретів порожні — лишились тільки назви ключів.
Справжні значення зберігаються в [User Secrets](https://learn.microsoft.com/aspnet/core/security/app-secrets)
поза репозиторієм і підхоплюються лише в середовищі `Development`.

Задати їх (з кореня репозиторію, значення підставте свої):

```bash
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=127.0.0.1;Port=5432;Database=toolsnap-db;Username=postgres;Password=REDACTED;Gss Encryption Mode=Disable;TimeZone=UTC" --project src/Api
dotnet user-secrets set "Jwt:Secret" "<випадковий рядок від 32 символів>" --project src/Api
dotnet user-secrets set "GeminiSettings:ApiKey" "<ключ з Google AI Studio>" --project src/Api
dotnet user-secrets set "Seed:AdminPassword" "<пароль першого адміністратора>" --project src/Api
dotnet user-secrets set "Seed:DemoPassword" "<пароль демо-користувачів>" --project src/Api
```

Потрібні ще два ключі шифрування, `Encryption:Key` та `Encryption:LookupKey` — без них API не
запускається. Як їх створити, зберегти копію та що налаштувати на хостингу —
[docs/security.md](docs/security.md).

Перевірити, які ключі задано: `dotnet user-secrets list --project src/Api`.

Обліковий запис розробника застосунку (роль `appdeveloper`, веде спільні системні
довідники, даних компаній не бачить) створюється під час старту, якщо задано
`Seed:AppDeveloperEmail` і `Seed:AppDeveloperPassword`. Іншим способом ця роль не
призначається.

### Тести

Інтеграційні тести (`tests/ToolSnap.IntegrationTests`) працюють з окремою базою
`toolsnap_test` на тому самому сервері: вона створюється й мігрується сама, базу розробки
тести не чіпають. Адреса сервера й пароль беруться з User Secrets проєкту `src/Api`
(`ConnectionStrings:DefaultConnection`), назва бази замінюється. API-тести піднімають
справжній API в памʼяті; звернень до Gemini вони не роблять.

```bash
dotnet test tests/ToolSnap.IntegrationTests
```

Для CI або іншого сервера рядок можна передати змінною середовища `TOOLSNAP_TEST_CONNECTION`
(вона має пріоритет; назва бази все одно замінюється на `toolsnap_test`). API-тести лишають
свої дані в `toolsnap_test`. Якщо рядка немає ніде, тести зупиняються з підказкою, що саме задати.

### Зміна пароля бази (Docker)

Змінна `POSTGRES_PASSWORD` діє лише під час першого створення контейнера, тому пароль
наявної бази міняється всередині PostgreSQL:

```bash
docker exec -it toolsnap-db psql -U postgres -c "ALTER USER postgres WITH PASSWORD 'REDACTED пароль>';"
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=127.0.0.1;Port=5432;Database=toolsnap-db;Username=postgres;Password=REDACTED пароль>;Gss Encryption Mode=Disable;TimeZone=UTC" --project src/Api
```

Після цього перезапустіть API. Дані в базі лишаються на місці.

У продакшні ті самі ключі задаються змінними середовища з подвійним підкресленням,
наприклад `ConnectionStrings__DefaultConnection`, `Jwt__Secret`, `GeminiSettings__ApiKey`.

## Структура

- `src/Api/` — контролери, DTO, налаштування застосунку, фільтри безпеки;
- `src/Application/` — CQRS-команди й запити, валідація, правила;
- `src/Domain/` — сутності та їхні правила;
- `src/Infrastructure/` — PostgreSQL, міграції EF Core, репозиторії, фонові завдання, Firebase;
- `tests/` — інтеграційні тести;
- `docs/` — безпека, офлайн-режим, Firebase, iOS, проєктування модулів, фонові сервіси,
  перевірка UI/UX.

## Ліцензія

MIT — див. файл [LICENSE](LICENSE).
