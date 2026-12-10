# Журнал нічної роботи 2026-12-10 → 2026-12-11

Гілка `work/overnight-2026-12-10` у трьох репозиторіях (ToolSnap, ToolSnap.Flutter,
ToolSnap.Admin), створена від `stage9-modules`. Без push, без злиття, без переписування історії.

## Вихідний стан (перед роботою)

| Репозиторій | Тести |
|---|---|
| Сервер | `dotnet test -c Release`: 166 пройдено, 0 впало |
| Flutter | `flutter analyze`: без зауважень; `flutter test`: 148; `flutter test test_a11y`: 12 |
| Адмінка | `npm run lint`: 0 помилок, 5 попереджень a11y; `vitest`: 77; `test:a11y`: 4 |

## (A) Документи і (B) дрібні виправлення — що вже було зроблено раніше

Перевірено за комітами на `stage9-modules` (2026-12-10), повторно не робилося:

| Пункт | Де | Коміт |
|---|---|---|
| docs/services.md, docs/ui-ux.md, «Архітектура» в README, посилання в modules-design, firebase.md, security.md | сервер | 7397962 |
| Дати в сповіщеннях «09.12.2026 20:30», пояс `Notifications:TimeZone` (Europe/Kyiv) | сервер | 8ba5805 |
| MIGRATION_PLAN, розділ 13 (U3–U6, U8) | Flutter | b921000 |
| U0 у застосунку (`flutter test test_a11y`) | Flutter | 7b30440 |
| U2 (К4, В8) | адмінка | 1aaa1d3 |
| U0 + U1 (К2, К3, В7, В12, «Change Password»), README «Перевірки доступності» | адмінка | eb1a1c8 |

Про «~13 хв»: відносне число в тексті нагадування **прибрано зовсім** (коміт 8ba5805), а не
перераховано: push може піти пізніше за постановку в чергу (повтори, немає пристрою), і
будь-яке «через N хв» застаріває. Тепер текст — точний час «Повернути до 09.12.2026 21:30».

## Кроки цієї ночі

### C0. Підготовка без зміни поведінки — готово
- `AddInfrastructureServices` = `AddInfrastructureCore` (база, шифрування, файли, налаштування
  сповіщень; без JWT) + JWT + `AddInProcessBackgroundJobs` за прапорцем
  `BackgroundJobs:InProcess` (типово `true`).
- `FileStorage:Root` (типово `uploads`) — `LocalFileStorage` бере теку з налаштування.
- `ApiFactory`: `Single` → `SingleOrDefault` (без прапорця завдання може бути не зареєстроване).
- Нові тести `InfrastructureRegistrationTests` (5): типово завдання є; `InProcess=false` — немає;
  ядро без `Jwt:Secret`; тека з налаштування.
- Тести сервера: 171/171.

### C1. Каркас сервісу сповіщень — готово
- `src/Workers/ToolSnap.Workers.Common` (бібліотека, `FrameworkReference Microsoft.AspNetCore.App`,
  без пакетів NuGet): `WorkerTenant` (компанія без HTTP), `DatabaseReadyCheck` (база доступна і
  немає незастосованих міграцій), JSON-логи `AddJsonConsole`, `/health/live`, `/health/ready`,
  прапорець `--health-check [url]` для healthcheck у compose (в образі aspnet немає curl).
- `src/Workers/ToolSnap.Notifications.Worker` (Sdk.Web, порт `127.0.0.1:5031` локально):
  ready = база + `FirebaseConfiguredCheck` (є файл ключа). Без міграцій.
- Тести `NotificationsWorkerHealthTests` (5): live без Firebase і JWT; ready 503 без ключа й без
  шляху у відповіді; ready 200 з базою й ключем; 503 при недоступній базі без пароля у
  відповіді; прапорець проби.
- Тести сервера: 176/176.

### C2. Перенесення розсилки — готово (без перевірки на телефоні)
- `INotificationOutbox.ClaimDueAsync`: `UPDATE … WHERE id IN (SELECT … FOR UPDATE SKIP LOCKED
  LIMIT n) RETURNING *`; оренда — це перенесення `next_attempt_at` на зараз + 2 хв (без міграції).
  `NotificationDispatcherJob` бере записи лише так. Сирий SQL — свідомий виняток із правила
  «лише EF» у CLAUDE.md (SKIP LOCKED у LINQ не виразити); усі значення — параметри `FromSql`.
- Рішення 1: `DeadlineCheckerJob` ставить `ReminderSentAt` і запис у черзі одним `SaveChanges`.
  `AfterDeliveryAsync` (позначка після доставки) прибрано. Якщо запис у черзі вже є (поставлений
  за старою семантикою), позначка просто зберігається. Після збою прохід зупиняється, щоб
  незбережена позначка не записалась без запису в черзі.
- Прапорець `BackgroundJobs:InProcess` тепер керує **лише доставкою** (розсилкою; з кроку 5 —
  обробкою розпізнавань). Продюсери (`DeadlineCheckerJob`, `SubscriptionReminderJob`) і
  `SyncJournalCleanupJob` завжди в API, де живуть їхні правила (як у плані). Тест кроку 0
  `In_process_false_registers_no_background_jobs` (написаний цієї ж ночі) замінено на
  `In_process_false_moves_only_delivery_out_of_api`.
- Сервіс сповіщень запускає ту саму розсилку з паузою `Worker:PollSeconds` (типово 5 с).
- Тести:
  - **змінено свідомо** `ToolRulesTests.Reminder_is_marked_sent_only_after_a_successful_send` →
    `Reminder_is_marked_sent_together_with_queueing_even_if_push_fails`: нова семантика рішення 1
    (позначка в мить постановки; невдала доставка її не знімає; другого запису немає);
  - нові: `Reminder_queued_before_the_change_gets_its_mark_on_the_next_scan`,
    `Two_dispatchers_running_at_once_send_each_notification_once` (два споживачі паралельно —
    кожне сповіщення рівно один раз), `A_claimed_item_is_taken_by_another_dispatcher_after_the_lease_expires`;
  - `ApiFactory` тепер прибирає й фонову розсилку (як раніше перевірку строків): тести запускають
    її самі, і фоновий прохід не захоплює записи посеред тесту.
- Тести сервера: 179/179; тести черги тричі поспіль зелені.
- Не перевірено: push на телефон від окремого сервісу (за умовою — Давид сам).

## Ухвалені рішення

1. `BackgroundJobs:InProcess` типово `true` в `appsettings.json`; `false` — лише в docker compose.
   Так API, який Давид запускає окремо, і далі надсилає push і (після кроку 5) обробляє
   розпізнавання сам. Відкат — нічого не робити: без compose поведінка як раніше.
2. Оренда запису черги — через `next_attempt_at`, без нової колонки `locked_until` (менше
   міграцій; для `detection_jobs` колонка `locked_until` буде, як у плані).

## Відкриті питання

(заповнюється)
