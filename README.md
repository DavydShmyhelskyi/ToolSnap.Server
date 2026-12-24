# ToolSnap — серверна частина (API)

ToolSnap — система обліку інструментів і техніки для підприємства: видача й повернення
інструменту з фотофіксацією, розпізнавання за фото (Google Gemini), історія дій, геолокація,
облік автопарку (техніка, причепи, пальне, обслуговування), кілька компаній в одній системі,
синхронізація для роботи без зв'язку.

**▶ Спробувати: [демо в браузері](https://davydshmyhelskyi.github.io/ToolSnap.Demo/)** — панель і застосунок з вигаданими даними, без встановлення й входу.

**📖 Документація: [davydshmyhelskyi.github.io/ToolSnap.Server](https://davydshmyhelskyi.github.io/ToolSnap.Server/)** —
встановлення з нуля, ролі, схеми, API, безпека, резервні копії. Окремо:
[панель](https://davydshmyhelskyi.github.io/ToolSnap.AdminReact/) і
[застосунок](https://davydshmyhelskyi.github.io/ToolSnap.Flutter/) з інструкціями до кожного екрана.

## Уся система

| Частина | Репозиторій | Хто користується | Стек |
|---|---|---|---|
| Сервер (тут) | [ToolSnap.Server](https://github.com/DavydShmyhelskyi/ToolSnap.Server) | панель і застосунок через REST API | ASP.NET Core 10, EF Core, PostgreSQL |
| Панель | [ToolSnap.AdminReact](https://github.com/DavydShmyhelskyi/ToolSnap.AdminReact) | власник, адміністратор, розробник застосунку | React 19, react-admin 5, MUI 7 |
| Застосунок | [ToolSnap.Flutter](https://github.com/DavydShmyhelskyi/ToolSnap.Flutter) | працівники й адміністрація на об'єкті | Flutter, Android |

```mermaid
flowchart LR
  app["Застосунок (Flutter)<br/>черга дій без мережі"] -- "REST, JWT" --> api
  panel["Панель (React)"] -- "REST, JWT, cookie" --> api
  api["API (ASP.NET Core)"] --> db[("PostgreSQL<br/>дані й черги")]
  api --> files[("Фото на диску")]
  detection["Сервіс розпізнавання"] --> db
  notifications["Сервіс сповіщень"] --> db
  detection --> gemini["Google Gemini"]
  notifications --> fcm["Firebase"] -. push .-> app
```

**Запустити все разом локально.** Склонуйте три репозиторії в одну теку: сервер як `ToolSnap`, панель як
`ToolSnap.Admin`, застосунок як `ToolSnap.Flutter` (так їх шукає лаунчер).

1. База, секрети й API: розділ [«Швидкий старт»](#швидкий-старт). API відповідає на `https://localhost:7062` і
   `http://localhost:5029`.
2. Панель, у теці `ToolSnap.Admin`: `npm install`, `npm run dev`.
3. Застосунок на емуляторі Android, у теці `ToolSnap.Flutter`: `flutter run --dart-define=API_BASE_URL=http://10.0.2.2:5029`.

У Windows, коли секрети вже задано, це саме одним кроком робить [лаунчер](#лаунчер-для-тестування-windows). Оновлювати починайте із сервера:
нові панель і застосунок розраховані на нього.

## Скріншоти

Дані вигадані. Панель показано в режимі презентації, застосунок — на емуляторі Android.

| Панель: огляд | Панель: каталог | Застосунок: головний екран |
|---|---|---|
| <img src="docs/screenshots/admin-01-overview.png" width="330" alt="Панель: огляд"> | <img src="docs/screenshots/admin-02-catalog.png" width="330" alt="Панель: каталог"> | <img src="docs/screenshots/mobile-01-home.png" width="150" alt="Застосунок: головний екран"> |

## Можливості

- вхід за email, телефоном чи іменем; окремі сесії для кожного пристрою; вхід у панель за кодом із телефону;
- ролі (власник, адміністратор, працівник, розробник застосунку) та ізоляція даних між компаніями;
- підписка компанії з обмеженим режимом після завершення;
- видача, повернення, передача інструменту, пошкодження, відповідальність, оцінка вартості;
- розпізнавання інструменту на фото (Gemini);
- перевірка фото кожної видачі й повернення: чи той інструмент і чи немає нових пошкоджень ([docs/services.md](docs/services.md));
- модуль техніки: автомобілі, спецтехніка, причепи, пальне, обслуговування, документи;
- статистика в «Огляді», імпорт даних з Excel;
- push-сповіщення (Firebase), синхронізація для роботи без зв'язку;
- робочий час, фотозвіти й оренда — додаткові модулі, які вмикає власник компанії (оренду клієнтам веде лише адміністрація);
- режим презентації з вигаданою компанією — лише для розробника застосунку ([docs/showcase.md](docs/showcase.md)).

Репорти про пошкодження з рішенням про борг, редагування змін і фотозвітів у межах строку, клички інструментів, переклад
(українська, англійська), доступ розробника з дозволу компанії — див. [docs/features-2026-12.md](docs/features-2026-12.md).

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

План, контракти, порівняння черг і ризики — [docs/services.md](docs/services.md).

| Документ | Про що |
|---|---|
| [architecture.md](docs/architecture.md) | процеси, шари, шлях запиту (діаграми) |
| [er-diagram.md](docs/er-diagram.md) | таблиці й зв'язки за модулями |
| [api.md](docs/api.md) | домовленості API, усі маршрути й права |
| [scenarios.md](docs/scenarios.md) | головні сценарії: видача, офлайн, борг, передача, вхід у панель |
| [offline.md](docs/offline.md) | синхронізація й конфлікти |
| [security.md](docs/security.md) | ключі, вхід, обмеження, хостинг |
| [adr/](docs/adr/README.md) | архітектурні рішення: чому саме так і якою ціною |
| [runbook.md](docs/runbook.md) | робочий сервер: перевірка, копія, відкат релізу |
| [testing.md](docs/testing.md) | які є тести й mutation testing |
| [slo.md](docs/slo.md) | цілі надійності, бюджет помилок, DORA |

Як це запускається:

- **Локально (як раніше):** лише API. З `BackgroundJobs:InProcess=true` (типово) розсилка
  сповіщень і обробка черги розпізнавання працюють усередині API — окремі процеси не потрібні.
- **На одній машині через `docker compose`:** `db`, `api`, `notifications`, `detection`,
  спільний том `uploads` (сервісу розпізнавання — лише для читання). У compose
  `BackgroundJobs__InProcess=false`, і цю роботу виконують окремі контейнери. Кожен процес
  підключається до бази своєю роллю з мінімальними правами й отримує лише свої секрети.

Розпізнавання тепер завжди йде через чергу `detection_jobs`: `POST photos-for-detection/detect/{id}`
ставить завдання (повторний виклик — те саме, без другого платного запиту), чекає результату
до 50 с (новий застосунок — `?wait=5`) і повертає або результат у старому форматі, або `202` з
`jobId`; стан — `GET detection-jobs/{id}`. Денний ліміт на компанію (типово 50) змінює
розробник застосунку в адмін-панелі. Коли результат готовий, а застосунок його ще не забрав,
приходить push з переходом на екран підтвердження.

## Швидкий старт

1. Встановіть .NET SDK 10 або новіший і Docker.
2. Запустіть PostgreSQL:

```bash
docker run --name toolsnap-db \
  -e POSTGRES_PASSWORD=<ваш пароль> \
  -e POSTGRES_USER=postgres \
  -e POSTGRES_DB=toolsnap-db \
  -p 5432:5432 \
  -d postgres:16
```

3. Задайте секрети розробки (розділ нижче) і запустіть API:

```bash
dotnet restore
dotnet run --project src/Api --launch-profile https
```

Міграції застосовуються самі під час старту. Swagger UI: https://localhost:7062/swagger

**Назви, на які спирається лаунчер.** Контейнер бази має зватися `toolsnap-db`, а теки поруч — `ToolSnap` (сервер),
`ToolSnap.Admin` і `ToolSnap.Flutter`. Назви репозиторіїв інші, тому вказуйте теку під час клонування:

```bash
git clone https://github.com/DavydShmyhelskyi/ToolSnap.Server.git ToolSnap
git clone https://github.com/DavydShmyhelskyi/ToolSnap.AdminReact.git ToolSnap.Admin
git clone https://github.com/DavydShmyhelskyi/ToolSnap.Flutter.git ToolSnap.Flutter
```

Інші назви можна задати в `scripts/dev-launcher.local.json`. Самому API назви байдужі.

## Лаунчер для тестування (Windows)

`scripts/dev-launcher.cmd` однією дією піднімає все для ручної перевірки. Потрібні Docker Desktop
(уже запущений, з контейнером `toolsnap-db`), .NET SDK 10, Node.js (із виконаним `npm install`
в адмінці), а для телефона — Flutter та Android SDK. Проєкти `ToolSnap.Admin` і
`ToolSnap.Flutter` шукаються в сусідніх теках.

**Запуск:** подвійний клік по `scripts\dev-launcher.cmd` або з кореня репозиторію:

```powershell
.\scripts\dev-launcher.cmd
```

Лише подивитися, що буде зроблено (нічого не запускає):

```powershell
.\scripts\dev-launcher.cmd -DryRun
```

**Що робить:**

1. не дає запустити себе двічі й прибирає залишки аварійного запуску;
2. `docker start toolsnap-db`, якщо контейнер не працює, і чекає готовності бази;
3. `dotnet run --project src/Api --launch-profile https`, чекає `/health/ready`;
4. dev-сервер адмінки на `http://127.0.0.1:5173/` і відкриває її в браузері;
5. вікно вибору: емулятор Android, телефон по Wi-Fi (QR), уже підключений телефон або нічого.
   Для телефона й емулятора: `adb reverse tcp:5029 tcp:5029`, збірка debug-APK з
   `API_BASE_URL=http://127.0.0.1:5029`, `adb install -r`, запуск застосунку.

**Зупинка:** кнопка «Завершити» або закриття вікна. Зупиняється лише те, що запустив лаунчер:
API, адмінка, емулятор, застосунок на телефоні, `adb reverse` та бездротове підключення;
контейнер — тільки якщо його запустив лаунчер. Томи й дані бази не чіпаються, adb-сервер і
Docker Desktop лишаються працювати. На випадок примусового завершення є два шари захисту:
Windows Job Object (процеси гинуть разом із лаунчером) і окремий сторожовий процес, який
після зникнення лаунчера прибирає решту. Якщо загинули обидва — прибере наступний запуск.

**QR.** Код малює бібліотека [QRCoder](https://github.com/codebude/QRCoder) (MIT) 1.6.0: один
DLL без залежностей, який працює у Windows PowerShell 5.1. Під час першого спарювання лаунчер
завантажує її з nuget.org, перевіряє SHA-256 і кладе в `scripts/.dev-launcher/lib`; проєкти
репозиторіїв не змінюються. Якщо телефон не знайдено за 60 с, з'являються поля для
«Спарювання за кодом».

**Налаштування** (необов'язково): скопіюйте `scripts/dev-launcher.example.json` у
`scripts/dev-launcher.local.json` і змініть шляхи, `androidSdk`, назву контейнера чи порт
адмінки. Стан, журнали й кеш — у `scripts/.dev-launcher/` (обидва поза git).

## 🔐 Секрети для розробки

У `appsettings*.json` значення секретів порожні — лишились тільки назви ключів.
Справжні значення зберігаються в [User Secrets](https://learn.microsoft.com/aspnet/core/security/app-secrets)
поза репозиторієм і підхоплюються лише в середовищі `Development`.

Задати їх (з кореня репозиторію, значення підставте свої):

```bash
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=127.0.0.1;Port=5432;Database=toolsnap-db;Username=postgres;Password=<ваш пароль>;Gss Encryption Mode=Disable;TimeZone=UTC" --project src/Api
dotnet user-secrets set "Jwt:Secret" "<випадковий рядок від 32 символів>" --project src/Api
dotnet user-secrets set "GeminiSettings:ApiKey" "<ключ з Google AI Studio>" --project src/Api
dotnet user-secrets set "Seed:AdminPassword" "<пароль першого адміністратора>" --project src/Api
```

Потрібні ще два **різні** ключі шифрування, без них API не запускається. Створити їх для нової бази
(PowerShell, значення на екран не виводяться):

```powershell
foreach ($name in "Encryption:Key", "Encryption:LookupKey") {
  $b = New-Object byte[] 32; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b)
  dotnet user-secrets set $name ([Convert]::ToBase64String($b)) --project src/Api | Out-Null
}
```

Наявну базу новими ключами не прочитати: API звіряє їх під час старту й з чужими не запускається. Копія ключів,
заміна й хостинг — [docs/security.md](docs/security.md).

| Ключ | Без нього |
|---|---|
| `ConnectionStrings:DefaultConnection`, `Jwt:Secret`, `Encryption:Key`, `Encryption:LookupKey` | API не стартує |
| `Seed:AdminPassword` | у порожній базі не з'явиться перший адміністратор (`admin@toolsnap.local`) |
| `GeminiSettings:ApiKey` | не працює розпізнавання, інструмент обирають вручну |
| `Firebase:ServiceAccountPath` | немає push, решта працює |
| `Seed:AppDeveloperEmail`, `Seed:AppDeveloperPassword` | немає розробника застосунку й режиму презентації |

**Firebase (необов'язково).** Потрібні два файли з одного проєкту Firebase, обидва поза git: `google-services.json`
у `ToolSnap.Flutter/android/app/` і ключ сервісного акаунта, шлях до якого вказує `Firebase:ServiceAccountPath`.
Покроково — [docs/firebase.md](docs/firebase.md).

**Демодані.** `Seed:DemoData=true` (так у `appsettings.Development.json`) готує вигадану компанію режиму презентації
під час старту, якщо створено розробника застосунку. У справжні компанії він нічого не додає. Вимкнути:
`dotnet user-secrets set "Seed:DemoData" "false" --project src/Api`.

Перевірити, які ключі задано: `dotnet user-secrets list --project src/Api`.

Обліковий запис розробника застосунку (роль `appdeveloper`, веде спільні системні
довідники, даних компаній не бачить) створюється під час старту, якщо задано
`Seed:AppDeveloperEmail` і `Seed:AppDeveloperPassword`. Іншим способом ця роль не
призначається.

### Усе разом у docker compose

```powershell
Copy-Item .env.example .env      # задайте значення: паролі, JWT_SECRET, ключі шифрування
docker compose up -d --build
docker compose ps                # api — healthy; notifications і detection — коли задано ключі Firebase і Gemini
```

- Секрети — лише у `.env` (він у `.gitignore`) або змінних середовища; зразок — `.env.example`.
- Ключ Firebase — файл `deploy/firebase/service-account.json` (або тека з `FIREBASE_KEY_DIR`);
  без нього сервіс сповіщень працює, але `/health/ready` показує «Firebase не налаштовано».
- Ролі бази створює `deploy/db/init/01-roles.sh` (лише на новому томі), права на таблиці видає
  одноразовий сервіс `db-grants` (`deploy/db/grants.sql`) після міграцій API.
- Перевірка стану: `GET /health/live` і `GET /health/ready` у кожного процесу.
- Зупинити, не видаляючи дані: `docker compose stop`.
- Сервер в інтернеті — HTTPS, панель на тому самому домені, щоденні перевірені копії: `docker-compose.hosting.yml`,
  покроково в [docs/site/hosting.md](docs/site/hosting.md).

### Фонові сервіси окремо від API (локально)

```powershell
dotnet run --project src/Workers/ToolSnap.Notifications.Worker   # http://127.0.0.1:5031/health/ready
dotnet run --project src/Workers/ToolSnap.Detection.Worker       # http://127.0.0.1:5032/health/ready
```

Секрети кожного — у його User Secrets (`--project src/Workers/...`): рядок підключення,
`Encryption:Key`, для сповіщень — `Firebase:ServiceAccountPath`, для розпізнавання —
`GeminiSettings:ApiKey` і `FileStorage:Root` (тека `uploads` API). Щоб API не робив ту саму
роботу, задайте йому `BackgroundJobs:InProcess=false`.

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
свої дані в `toolsnap_test`. Без цієї змінної тести беруть сервер робочої бази, тож безпечніше дати їм окремий:

```bash
docker run --rm -d --name toolsnap-test-db -e POSTGRES_PASSWORD=test -p 55432:5432 postgres:16
TOOLSNAP_TEST_CONNECTION="Host=127.0.0.1;Port=55432;Username=postgres;Password=test" dotnet test -c Release
docker stop toolsnap-test-db
```

Те саме в PowerShell:

```powershell
docker run --rm -d --name toolsnap-test-db -e POSTGRES_PASSWORD=test -p 55432:5432 postgres:16
$env:TOOLSNAP_TEST_CONNECTION = "Host=127.0.0.1;Port=55432;Username=postgres;Password=test"
dotnet test -c Release
docker stop toolsnap-test-db
Remove-Item Env:TOOLSNAP_TEST_CONNECTION
```

Якщо рядка немає ніде, тести зупиняються з підказкою, що саме задати. Права кожного маршруту звіряє `RouteAccessTests`: новий
маршрут треба додати в `tests/ToolSnap.IntegrationTests/Http/RouteAccess.tsv`.

### Зміна пароля бази (Docker)

Змінна `POSTGRES_PASSWORD` діє лише під час першого створення контейнера, тому пароль
наявної бази міняється всередині PostgreSQL:

```bash
docker exec -it toolsnap-db psql -U postgres -c "ALTER USER postgres WITH PASSWORD '<новий пароль>';"
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=127.0.0.1;Port=5432;Database=toolsnap-db;Username=postgres;Password=<новий пароль>;Gss Encryption Mode=Disable;TimeZone=UTC" --project src/Api
```

Після цього перезапустіть API. Дані в базі лишаються на місці.

У продакшні ті самі ключі задаються змінними середовища з подвійним підкресленням,
наприклад `ConnectionStrings__DefaultConnection`, `Jwt__Secret`, `GeminiSettings__ApiKey`.

## Структура

- `src/Api/` — контролери, DTO, налаштування застосунку, фільтри безпеки;
- `src/Application/` — CQRS-команди й запити, валідація, правила;
- `src/Domain/` — сутності та їхні правила;
- `src/Infrastructure/` — PostgreSQL, міграції EF Core, репозиторії, фонові завдання, Firebase;
- `src/Detection/` — розпізнавання (Gemini, промпт, обробка черги `detection_jobs`);
- `src/Workers/` — окремі процеси: `ToolSnap.Notifications.Worker`, `ToolSnap.Detection.Worker`
  і спільна бібліотека `ToolSnap.Workers.Common` (health-checks, JSON-логи);
- `deploy/` — ролі бази й права для docker compose, проксі, скрипти копій, тека ключа Firebase;
- `tests/` — модульні та інтеграційні тести;
- `docs/` — архітектура, база, API, сценарії, безпека, офлайн-режим, Firebase, iOS, модулі,
  фонові сервіси, перевірка UI/UX.

## Ліцензія

MIT — див. файл [LICENSE](LICENSE).
