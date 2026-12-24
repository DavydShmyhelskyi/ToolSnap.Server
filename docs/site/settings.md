# Налаштування

Сервер читає налаштування з трьох місць; кожне наступне перекриває попереднє:

1. `src/Api/appsettings.json` — типові значення без секретів;
2. **User Secrets** — лише на комп'ютері розробника (середовище `Development`);
3. **змінні середовища** — на сервері й у Docker. Двокрапка в назві замінюється на `__`: `Jwt:Secret` → `Jwt__Secret`.

У Docker Compose все це зібрано у файлі `.env`.

## Без чого сервер не запуститься

| Налаштування | У `.env` | Що це |
|---|---|---|
| `ConnectionStrings:DefaultConnection` | складається сам | адреса бази, користувач і пароль |
| `Jwt:Secret` | `JWT_SECRET` | підпис токенів, від 32 символів |
| `Encryption:Key` | `ENCRYPTION_KEY` | шифрує пошту, телефон і номер пристрою |
| `Encryption:LookupKey` | `ENCRYPTION_LOOKUP_KEY` | потрібен, щоб знайти людину за поштою чи телефоном |

Під час старту сервер звіряє ключі шифрування з базою й із чужими ключами не запускається.

## Що вмикає окремі можливості

| Налаштування | У `.env` | Без нього |
|---|---|---|
| `Seed:AdminPassword` | `SEED_ADMIN_PASSWORD` | у порожній базі не з'явиться перший власник |
| `GeminiSettings:ApiKey` | `GEMINI_API_KEY` | немає розпізнавання й звірки фото, інструмент обирають вручну |
| `Firebase:ServiceAccountPath` | файл у теці `FIREBASE_KEY_DIR` | немає push, решта працює |
| `Email:Provider` = `smtp` і скринька | `EMAIL_PROVIDER`, `EMAIL_USER`, `EMAIL_PASSWORD`, `EMAIL_PUBLIC_BASE_URL` | листи пишуться лише в журнал |
| `Seed:AppDeveloperEmail`, `Seed:AppDeveloperPassword` | `SEED_APPDEVELOPER_EMAIL`, `SEED_APPDEVELOPER_PASSWORD` | немає розробника застосунку: нікому змінити ліміт розпізнавань і спільні довідники |

### Ключ Gemini

1. Створіть ключ у [Google AI Studio](https://aistudio.google.com/).
2. Задайте його: `dotnet user-secrets set "GeminiSettings:ApiKey" "<ключ>" --project src/Api` або `GEMINI_API_KEY` у `.env`.
3. Перезапустіть сервер.

Скільки запитів дозволяє сам Google, залежить від вашого тарифу; дивіться там же, в AI Studio. Про ліміти ToolSnap —
[Розпізнавання і звірка фото](gemini.md#ліміти).

### Push через Firebase

Потрібні **два** файли з одного проєкту Firebase, обидва поза git:

- `google-services.json` — у застосунок, тека `android/app/`;
- ключ сервісного акаунта — серверу, шлях у `Firebase:ServiceAccountPath`.

Покрокова інструкція зі створенням проєкту:
[docs/firebase.md](https://github.com/DavydShmyhelskyi/ToolSnap.Server/blob/master/docs/firebase.md).

## Вхід і сесії

| Налаштування | Типово | Що означає |
|---|---|---|
| `Sessions:MobileDays` | 60 | стільки днів телефон лишається у вході без звернень до сервера |
| `Sessions:AdminHours` | 12 | стільки годин діє вхід у панель |
| `AdminLogin:AllowPassword` | `true` | `false` — у панель лише за кодом із застосунку |
| `Login:MaxFailures` | 5 | невдалих спроб поспіль з однієї адреси до блокування логіна |
| `Login:MaxFailuresPerLogin` | 50 | те саме з усіх адрес разом |
| `Login:MaxTakenLogins` | 30 | скільки разів за цей час людина може дізнатися, що пошта, телефон чи логін уже зайняті |
| `Login:LockoutMinutes` | 15 | на скільки хвилин |
| `RateLimits:LoginPerMinute` | 10 | спроб входу за хвилину з однієї адреси |
| `RateLimits:RegisterPerHour` | 5 | реєстрацій за годину з однієї адреси |

## Підписка

| Налаштування | Типово | Що означає |
|---|---|---|
| `Subscription:GraceDays` | 30 | скільки днів після кінця періоду все працює повністю |
| `Subscription:AcceptOfflineActionsDays` | 14 | скільки днів ще приймаються дії, зроблені на телефоні до обмеження |
| `Subscription:ReminderDaysBefore` | 7 | за скільки днів нагадати власнику |
| `Subscription:ReminderEveryDays` | 3 | як часто нагадувати далі |
| `Subscription:PriceMonth`, `PriceQuarter`, `PriceYear` | 300, 800, 3000 | ціни в гривнях |
| `Subscription:AllowStubPayments` | `false` | дозволити заглушку оплати поза режимом розробки |

!!! warning "Справжньої оплати ще немає"
    У коді є лише заглушка: вона «проводить» оплату без грошей. Поза режимом розробки вона вимкнена, тож оплатити
    підписку там неможливо, доки не під'єднано платіжний сервіс. Перша компанія, створена під час встановлення, має рік
    підписки одразу.

## Файли, фото й перевірки

| Налаштування | Типово | Що означає |
|---|---|---|
| `FileStorage:Root` | `uploads` | тека з фото й чеками |
| `Attention:ConfidenceThreshold` | 0,7 | нижче цієї впевненості модель на фото позначається як сумнівна |
| `Attention:DamageConfidence` | 0,6 | від цієї впевненості нове пошкодження — привід сповістити адміністрацію |
| `Attention:MaxDistanceMeters` | 50 | далі від локації — позначка «Далеко від локації» |
| `Attention:TimeGapHours` | 24 | більша різниця між телефоном і сервером — позначка «Розбіжність у часі» |
| `Import:MaxRows`, `Import:MaxFileMegabytes` | 2000, 5 | межі імпорту з Excel |
| `Notifications:TimeZone` | `Europe/Kyiv` | пояс для часу в сповіщеннях, денного ліміту, доби табеля й фотозвітів |
| `Notifications:DeviceStaleDays` | 30 | телефон, який стільки мовчить, push більше не отримує |
| `Sync:JournalRetentionDays` | 62 | скільки днів зберігати журнал змін для телефонів |

## Розпізнавання

| Налаштування | У `.env` | Типово |
|---|---|---|
| `GeminiSettings:Model` | — | `gemini-3.5-flash` |
| `GeminiSettings:TimeoutSeconds` | `GEMINI_TIMEOUT_SECONDS` | 120 (межі 10–600) |
| `Detection:DefaultDailyLimit` | — | 50 на компанію, доки розробник застосунку не змінить у панелі |
| `Detection:MaxConcurrency` | `DETECTION_MAX_CONCURRENCY` | 4 одночасно (1–32) |
| `Detection:MaxConcurrencyPerCompany` | `DETECTION_MAX_CONCURRENCY_PER_COMPANY` | 2 від однієї компанії (1–32) |

## Панель на іншому домені

Якщо панель відкривають з іншої адреси, ніж сервер, впишіть її в `ADMIN_ORIGIN` (`Cors:AdminOrigins:0`), інакше браузер не
пустить запити. Обидві адреси мають бути піддоменами одного домену. Коли панель і сервер на одному домені, а сервер
доступний за `/api`, задайте натомість `Sessions__CookiePath=/api/auth`.
