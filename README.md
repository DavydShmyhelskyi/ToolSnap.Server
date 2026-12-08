# ToolSnap — Backend API

ToolSnap is a backend service designed for managing, issuing, and returning tools within an enterprise.  
The system is built using **ASP.NET Core**, **Entity Framework Core**, **JWT authentication**, and follows clean, maintainable architectural principles.

---

## 🚀 Features
- User authentication (JWT)
- Tool issuing and returning workflows
- Photo documentation for tool operations
- Geolocation tracking linked to user actions
- Tool dictionary management (types, brands, models)
- Operation history and auditing
- REST API with Swagger/OpenAPI documentation

---

## 🛠 Tech Stack
- **ASP.NET Core 8 Web API**
- **Entity Framework Core**
- **MediatR**
- **FluentValidation**
- **JWT Authentication**
- **Swagger / OpenAPI**

### 🗄 Database
- **PostgreSQL**
- Runs inside **Docker** to ensure consistent development environments.

---

## 🐳 Docker + PostgreSQL

The backend uses PostgreSQL running inside a Docker container.

Example command to start a local database instance:

```bash
docker run --name toolsnap-db \
  -e POSTGRES_PASSWORD=yourpassword \
  -e POSTGRES_USER=postgres \
  -e POSTGRES_DB=toolsnap-db \
  -p 5432:5432 \
  -d postgres:latest
```

> Replace `yourpassword` with your local database password.  
> Real secrets should be stored via environment variables or Secret Manager, not inside source code.

---

## ▶️ Run the Project

```bash
dotnet restore
dotnet ef database update
dotnet run
```

Swagger UI:  
➡ **https://localhost:7062/swagger**

---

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

## 📁 Project Structure
- `Api/` — Controllers, DTOs, application configuration  
- `Application/` — CQRS logic, business processes, validation  
- `Domain/` — Domain entities and core rules  
- `Infrastructure/` — PostgreSQL context, EF Core migrations, repositories  

---

## 📄 License
This project is intended for learning, research, and demonstration purposes.
