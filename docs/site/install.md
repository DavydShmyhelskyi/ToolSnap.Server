# Встановлення й запуск

Є два шляхи. Виберіть свій:

- **[Docker Compose](#docker-compose)** — готові образи, нічого збирати не треба. Для сервера або щоб швидко подивитися.
- **[Локально для розробки](#локально-для-розробки)** — запуск із коду. Для Windows є [лаунчер](#лаунчер-для-windows), який
  піднімає все однією дією.

## Docker Compose

Потрібен лише Docker. Команди виконуйте в терміналі.

1. Завантажте код і перейдіть у теку:

    ```bash
    git clone https://github.com/DavydShmyhelskyi/ToolSnap.Server.git
    cd ToolSnap.Server
    git switch --detach v1.0.0
    ```

2. Створіть файл `.env` зі зразка:

    === "Windows (PowerShell)"

        ```powershell
        Copy-Item .env.example .env
        ```

    === "Linux, macOS"

        ```bash
        cp .env.example .env
        ```

3. Відкрийте `.env` і замініть усі значення «змініть-мене»:

    | Рядок | Що вписати |
    |---|---|
    | `POSTGRES_PASSWORD`, `API_DB_PASSWORD`, `NOTIFICATIONS_DB_PASSWORD`, `DETECTION_DB_PASSWORD` | чотири різні довгі паролі з літер і цифр |
    | `JWT_SECRET` | випадковий рядок, щонайменше 32 символи |
    | `ENCRYPTION_KEY`, `ENCRYPTION_LOOKUP_KEY` | два **різні** ключі, команда нижче |
    | `SEED_ADMIN_PASSWORD` | пароль першого власника компанії |
    | `TOOLSNAP_VERSION` | `1.0.0` |

    Ключ шифрування (виконайте двічі, щоб отримати два):

    === "Windows (PowerShell)"

        ```powershell
        $b = New-Object byte[] 32; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b); [Convert]::ToBase64String($b)
        ```

    === "Linux, macOS"

        ```bash
        openssl rand -base64 32
        ```

    !!! danger "Збережіть ключі шифрування"
        Без `ENCRYPTION_KEY` і `ENCRYPTION_LOOKUP_KEY` ніхто не зможе увійти, а пошти й телефони не прочитати навіть із
        копії бази. Покладіть їх у менеджер паролів **окремо** від копій бази.

4. Завантажте образи й запустіть:

    ```bash
    docker compose pull api notifications detection
    docker compose up -d --no-build
    ```

5. Перевірте, що все живе:

    ```bash
    docker compose ps
    curl http://127.0.0.1:8080/health/ready
    ```

    Має відповісти `Healthy`. База створюється сама під час першого запуску.

Увійдіть у [панель](https://davydshmyhelskyi.github.io/ToolSnap.AdminReact/) поштою `admin@toolsnap.local` (або своєю з
`SEED_ADMIN_EMAIL`) і паролем із `SEED_ADMIN_PASSWORD`. Перша компанія отримує підписку на рік.

!!! note "Сервіси `notifications` і `detection` можуть бути «unhealthy»"
    Це навмисно, поки не задано ключ Firebase і ключ Gemini. Решта системи працює: інструмент просто обирають вручну, а
    push не приходять.

Зупинити, не видаляючи даних: `docker compose stop`. Для справжнього використання потрібен HTTPS і копії за розкладом:
[Сервер в інтернеті](hosting.md).

## Локально для розробки

Потрібні [.NET SDK 10](https://dotnet.microsoft.com/download) або новіший, Docker і Git.

1. Завантажте код. Назви тек важливі для лаунчера:

    ```bash
    git clone https://github.com/DavydShmyhelskyi/ToolSnap.Server.git ToolSnap
    git clone https://github.com/DavydShmyhelskyi/ToolSnap.AdminReact.git ToolSnap.Admin
    git clone https://github.com/DavydShmyhelskyi/ToolSnap.Flutter.git ToolSnap.Flutter
    cd ToolSnap
    ```

2. Запустіть базу. Замість `<пароль>` придумайте свій:

    ```bash
    docker run --name toolsnap-db -e POSTGRES_PASSWORD=<пароль> -e POSTGRES_DB=toolsnap-db -p 127.0.0.1:5432:5432 -d postgres:16
    ```

    `127.0.0.1` означає, що до бази можна достукатися лише з цього комп'ютера.

3. Задайте секрети. Вони зберігаються поза кодом, у «User Secrets»:

    ```powershell
    dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=127.0.0.1;Port=5432;Database=toolsnap-db;Username=postgres;Password=<пароль>;Gss Encryption Mode=Disable;TimeZone=UTC" --project src/Api
    dotnet user-secrets set "Jwt:Secret" "<випадковий рядок від 32 символів>" --project src/Api
    dotnet user-secrets set "Seed:AdminPassword" "<пароль першого власника>" --project src/Api
    foreach ($name in "Encryption:Key", "Encryption:LookupKey") {
      $b = New-Object byte[] 32; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b)
      dotnet user-secrets set $name ([Convert]::ToBase64String($b)) --project src/Api | Out-Null
    }
    ```

4. Запустіть сервер:

    ```bash
    dotnet run --project src/Api --launch-profile https
    ```

    Він відповідає на `https://localhost:7062` і `http://localhost:5029`. Опис API з кнопками «спробувати»:
    `https://localhost:7062/swagger` (лише в режимі розробки).

5. Запустіть [панель](https://davydshmyhelskyi.github.io/ToolSnap.AdminReact/install/) і
   [застосунок](https://davydshmyhelskyi.github.io/ToolSnap.Flutter/install/) за їхніми інструкціями.

Необов'язкові ключі (Gemini, Firebase, пошта) — на сторінці [Налаштування](settings.md).

## Лаунчер для Windows

Коли секрети задано, а в теці панелі виконано `npm install`, усе разом піднімає один файл:

```powershell
.\scripts\dev-launcher.cmd
```

Він запускає контейнер бази, сервер і панель, відкриває панель у браузері й пропонує вибрати телефон або емулятор:

1. перевіряє, що не запущений двічі, і прибирає залишки попереднього запуску;
2. `docker start toolsnap-db` і чекає, доки база готова;
3. запускає сервер і чекає на `/health/ready`;
4. запускає панель на `http://127.0.0.1:5173/`;
5. для телефона чи емулятора збирає застосунок, встановлює **поверх** наявного й запускає.

Кнопка «Завершити» зупиняє лише те, що запустив сам лаунчер. Дані бази він не чіпає. Подивитися, що буде зроблено, без
запуску: `.\scripts\dev-launcher.cmd -DryRun`.

Інші шляхи, назву контейнера чи порт задайте в `scripts/dev-launcher.local.json` (зразок поруч:
`dev-launcher.example.json`).

## Тести

Тестам потрібна окрема база, щоб не чіпати робочу:

```bash
docker run --rm -d --name toolsnap-test-db -e POSTGRES_PASSWORD=test -p 55432:5432 postgres:16
TOOLSNAP_TEST_CONNECTION="Host=127.0.0.1;Port=55432;Username=postgres;Password=test" dotnet test -c Release
docker stop toolsnap-test-db
```

До Gemini й Firebase тести не звертаються.
