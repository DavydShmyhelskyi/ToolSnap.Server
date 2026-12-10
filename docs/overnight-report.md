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

### C3. Dockerfile і docker compose — готово, перевірено запуском
- `src/Api/Dockerfile`, `src/Workers/ToolSnap.Notifications.Worker/Dockerfile` (sdk:10.0 →
  aspnet:10.0, користувач `app`, порт 8080), `.dockerignore`.
- API отримав `/health/live`, `/health/ready` (база) без токена і прапорець `--health-check`
  (в образі немає curl) — `Api/Modules/HealthModule.cs`.
- `docker-compose.yml`: `db` (postgres:16), `api`, `db-grants` (одноразово, після healthy API),
  `notifications`; томи `db-data`, `uploads`. У compose `BackgroundJobs__InProcess=false`.
- Ролі БД (`deploy/db/init/01-roles.sh`, лише для нової бази compose): `toolsnap_api` — власник
  бази й схеми (міграції), `toolsnap_notifications`, `toolsnap_detection` — лише CONNECT/USAGE.
  Права на таблиці — `deploy/db/grants.sql` (ідемпотентний, запускає `db-grants`):
  сповіщенням — SELECT/UPDATE `notification_outbox`, SELECT `users, roles, files,
  user_sessions`, SELECT/DELETE `user_devices`, SELECT `__EFMigrationsHistory`.
- Секрети лише зі змінних: `.env` (у `.gitignore`), зразок `.env.example` із заглушками.
  Ключ Firebase — тека `deploy/firebase/` (там лише README; `*.json` ігнорується) або
  `FIREBASE_KEY_DIR`.
- `.gitattributes`: `*.sh` і `deploy/**` — лише LF (інакше скрипт ініціалізації не виконається).
- Сервісу сповіщень досить `Encryption:Key`: `PersonalDataProtector.WithoutLookup` /
  `FromConfigurationLookupOptional`; без ключа пошуку `Lookup` кидає виняток. API, як і раніше,
  вимагає обидва ключі. Тести `ProtectorWithoutLookupTests` (4), `HealthTests` (3);
  тест сервісу сповіщень тепер стартує без `LookupKey`.
- **Перевірено запуском** (проєкт `-p toolsnap-overnight-test`, порт API 58080, одноразові
  випадкові секрети у файлі поза репозиторієм; `toolsnap-db` не чіпався):
  - `compose config` — без помилок; образи зібрано;
  - `db`, `api` — healthy; `db-grants` — вийшов з кодом 0; міграції API застосовано ролі
    `toolsnap_api`;
  - `notifications` — **unhealthy, як і очікувалось**: немає ключа Firebase (`/health/ready`
    показує «Firebase не налаштовано»);
  - тестовий запис у черзі сервіс узяв під роллю `toolsnap_notifications` і відклав
    («Пристрій ще не зареєстровано») — прав вистачає;
  - роль сповіщень не читає `tools` і не видаляє з черги (`permission denied`).
  - Стек зупинено `docker compose stop` (контейнери й томи тестового проєкту лишилися — їх можна
    прибрати `docker compose -p toolsnap-overnight-test down -v`, коли не потрібні).
- У логах API в контейнері є безпечне попередження Npgsql про `libgssapi_krb5.so.2` (Kerberos
  не використовується) і очікувана помилка першого `SELECT … __EFMigrationsHistory` на порожній
  базі.
- Тести сервера: 186/186.

### C4. CI — готово (локально перевірено синтаксис; сам CI не запускався, бо без push)
- `.github/workflows/ci.yml`: нове завдання `docker-images` — `docker compose --env-file
  .env.example config` і `docker build` обох образів **без публікації**.
- Тести черги (`NotificationOutboxTests`, у т. ч. два споживачі й оренда) входять у наявний
  `dotnet test` на сервісі Postgres CI — окремий крок не потрібен.
- `.env.example`: ключі шифрування — заглушки «змініть-мене…» замість порожніх (інакше
  `compose config` не проходить; із заглушкою API впаде з «має бути в base64», а не стартує з
  порожнім ключем).
- Перевірено локально: YAML читається (`build-and-test`, `docker-images`), `compose config` зі
  зразком — без помилок, тести черги зелені.

### C5. Черга розпізнавання (сервер) — готово, перевірено тестами й у compose (без справжнього Gemini)
- **Резервна копія перед міграцією:** `backups/toolsnap-before-overnight-detection.dump`
  (pg_dump -Fc у контейнері `toolsnap-db`, 196 КБ, `pg_restore -l` — 58 таблиць з даними).
  **Міграцію до бази розробки я не застосовував** і API Давида не перезапускав: вона застосується
  сама, коли API запуститься на цьому коді.
- Міграція `20261210223431_DetectionJobs` — лише додає: таблиці `detection_jobs`,
  `company_detection_limits`, `system_settings` та індекси (видалення — лише в `Down`).
- `src/Detection/ToolSnap.Detection` (нова бібліотека): `GeminiService`, `DetectionPromptBuilder`,
  `ToolDetectionResult` перенесено з Api (`git mv`, простір імен `ToolSnap.Detection`);
  `DetectionJobProcessor` — захоплення `SKIP LOCKED` з орендою 3 хв, не більше
  `Detection:MaxConcurrency` (2) одночасних викликів, компанія — явно із завдання
  (`UseCompany`), кеш за SHA-256 (фото + текст промпта + версія промпта + модель, лише в межах
  компанії), 429 → повтор після `Retry-After`, 5xx/мережа/таймаут → повтори 5, 10, 20 с, після
  4 спроб `dead`; «немає фото» і «ключ не задано» → `failed` без повторів.
- `src/Workers/ToolSnap.Detection.Worker`: ready = база + ключ Gemini + тека фото читається;
  Dockerfile; у compose — сервіс `detection`, том `uploads` **лише для читання**, роль
  `toolsnap_detection` (SELECT/UPDATE `detection_jobs`, SELECT фото й каталогу, SELECT/INSERT
  `notification_outbox`). API в compose більше не отримує ключ Gemini.
- API: `POST photos-for-detection/detect/{sessionId}` ставить завдання (повтор — те саме) і чекає
  до `Detection:WaitSeconds` (50): 200 у старому форматі + `jobId`, інакше 202 `{jobId}`.
  Сесія без фото — 404, як і раніше (ліміт не витрачається). `GET detection-jobs/{id}` — статус і
  результат, чужий — 404, перше читання ставить `result_seen_at`.
- Денний ліміт (рішення 2): доба — за поясом `Notifications:TimeZone` (Київ); 429 «Денний ліміт
  розпізнавань вичерпано. Оберіть інструмент вручну.». `appdeveloper`: `GET/PUT
  system/detection-limit`, `GET system/detection-limit/companies` (лише id, назва, окремий і
  чинний ліміт), `GET/PUT/DELETE system/detection-limit/companies/{id}`.
- З `BackgroundJobs:InProcess=true` (типово) обробник черги працює в самому API — для
  Давидового запуску без compose нічого не змінюється, крім нових маршрутів.
- Тести (`DetectionQueueTests`, 11; `DetectionWorkerHealthTests`, 1): повторний POST — той самий
  `jobId` і один виклик Gemini; очікування → 200; чуже завдання (інша компанія, інший працівник)
  → 404, `result_seen_at` після першого читання; 5xx → повтори → `dead`; 429 з `Retry-After`;
  кеш без виклику Gemini; два обробники не беруть одне завдання; промпт компанії A без брендів B;
  ліміт 2 → третє 429, повтор не витрачає ліміт, після видалення окремого значення — системне;
  appdeveloper бачить лише список компаній, 403 на дані компаній, власник — 403 на ліміти;
  обмежена підписка → 402.
- **Змінено наявний тест:** `CompanyIsolationTests.Every_route_taking_an_id_is_covered` — це
  перелік маршрутів, і кожен новий маршрут треба внести; нові маршрути внесено з поясненням, що їх
  перевіряє `DetectionQueueTests`. Логіку тесту не змінено.
- Compose (той самий тестовий проєкт): усі сервіси, крім `notifications` (немає Firebase), healthy;
  завдання, вставлене в чергу, сервіс розпізнавання взяв під роллю `toolsnap_detection` і завершив
  `failed` «У сесії немає фото» (виклику Gemini немає — навмисно, щоб не звертатися назовні);
  роль не читає `users`.
- Тести сервера: 198/198.

### C7 (сервер). Push «результат готовий» — готово, перевірено тестами
- Обробник черги, завершивши завдання успішно (і якщо результат ще не забрано), у тому самому
  `SaveChanges` ставить у `notification_outbox` запис `detection_ready` з ключем
  `detection:<jobId>`, маршрутом `/detection/<jobId>` і `next_attempt_at` = завершення + 10 с
  (`NotificationOutboxItem.NewNotBefore`, `INotificationOutbox.EnqueueNotBeforeAsync`).
- Розсилка перед надсиланням `detection_ready` перевіряє `result_seen_at`: уже забрано — `skipped`.
- Роль `toolsnap_notifications` отримала SELECT на `detection_jobs` (grants.sql).
- Тести (3): запис із затримкою й маршрутом, push лише після 10 с; результат забрано
  опитуванням — push немає, запис `skipped`; повторне завершення — другого запису немає.
- Застосунок (перехід за маршрутом `/detection/<jobId>`) — у кроці 6/7 Flutter нижче.

### C5 (адмінка). Розділ «Ліміт розпізнавань» — готово, перевірено тестами
- Сервер: розробник застосунку (`appdeveloper`) тепер може увійти в панель (паролем, де він
  дозволений, і кодом) — раніше панель пускала лише замовника й адміністратора. Даних компаній він
  і далі не бачить (403, тест). Коміт `2e8533a`.
- Адмінка (`359d44d`): роль `appdeveloper` у `utils/roles.js` (зона `system`, решта — ні); меню
  для неї — лише «Система → Ліміт розпізнавань»; «Огляд» замість статистики показує посилання на
  розділ; сторінка `features/detectionLimit`: типовий ліміт, окремі значення компаній (лише назва
  й ліміт), пошук за назвою, перевірка 0–100 000, помилка завантаження видна (`role="alert"`).
- Тести адмінки: 86 → 88 (з В10); `test:a11y` 4/4; lint — 0 помилок, ті самі 5 попереджень;
  `npm run build` — успішно.

### В10 і В11 — готово
- Адмінка (`3e89e03`): дзвіночок — «Сповіщення: 3 нові» (з правильним закінченням) у підказці й
  `aria-label`. Тест `bellLabel.test.js`.
- Застосунок (`6fa2b39`): дзвіночок — `S.notificationsWithCount`; на вході — кнопка
  «Показати пароль / Сховати пароль». **Змінено наявні тести** `liability_test`,
  `stage2_flows_test`: вони шукали дзвіночок за підказкою «Сповіщення», а підказка тепер містить
  кількість (нова семантика В10) — шукають за `S.notificationsWithCount(n)`, перевірки ті самі.

### C6 і C7 (застосунок) + U3 — готово, перевірено тестами (не на телефоні)
- Сервер (`3580806`): `POST detect?wait=N` — новий застосунок чекає 5 с і далі опитує; старий
  параметра не передає й чекає 50 с, як і раніше.
- Застосунок (`d5a309a`):
  - `DetectionRepository.startDetection` (200 → результат, 202 → `jobId`, 429 → «Денний ліміт
    розпізнавань вичерпано. Оберіть інструмент вручну.» і ручний вибір) і `jobStatus`;
  - чернетка `DetectionDraft` у `SharedPreferences` (`DetectionDraftStore`, живе 30 хв):
    сесія, локація, режим, `jobId`, результат;
  - екран зйомки: опитування з паузами 2, 3, 5, 8 с (до 3 хв), текст «Розпізнаємо… зазвичай до
    хвилини. Можна вийти з екрана — результат збережеться й прийде сповіщенням.», кнопка
    «Скасувати», помилка **вгорі** з `Semantics(liveRegion: true)` (В2), «…або оберіть вручну» в
    тексті «нічого не розпізнано»;
  - маршрут `/detection/<jobId>` (`DetectionResumeScreen`): результат із чернетки, а якщо його ще
    немає — з `GET detection-jobs/{id}`; без чернетки — пояснення й «На головну»;
  - К1: перед блокуванням PIN маршрутизатор запам'ятовує верхній екран (зйомка чи
    `/detection/<jobId>`), після PIN повертає туди; зйомка продовжує чекати ту саму чернетку;
  - крок 7: push із маршрутом `/detection/<jobId>` відкриває той самий екран; поки цей екран
    відкритий, push про нього не показується (`NotificationRepository.hideWhileShowing`).
  - Старий сервер без черги (200 без `jobId`) і демо працюють як раніше (екран `/confirm`).
- Тести застосунку: 150 → 161 (`test/ui/detection_queue_test.dart`, 11: очікування й результат,
  PIN на підтвердженні — той самий екран без повторного запиту, PIN під час очікування, скасування,
  push після виходу з екрана, немає чернетки, ліміт, помилка вгорі з liveRegion, чернетка й
  push-фільтр); `test_a11y` 12/12; `flutter analyze` — без зауважень.
- Не перевірено: на телефоні (push, справжній Firebase, справжній Gemini) — за умовою це робить
  Давид.

## Ухвалені рішення (усі легко відкотити)

1. `BackgroundJobs:InProcess` типово `true` в `appsettings.json`; `false` — лише в docker compose.
   API, який Давид запускає сам, і далі надсилає push і обробляє розпізнавання. Прапорець керує
   лише доставкою; продюсери й очищення журналу — завжди в API.
2. Оренда запису `notification_outbox` — через `next_attempt_at`, без нової колонки.
3. Порт API в compose типово 8080 (`API_PORT`), щоб не конфліктувати з локальним 5029.
4. Права сервісів на таблиці видає одноразовий сервіс `db-grants` після міграцій API.
5. Ліміт рахується за київською добою; кеш розпізнавань — лише в межах компанії; ліміт 0–100 000.
6. Відповідь 200 з `POST detect` має нове поле `jobId`; новий застосунок передає `?wait=5`.
7. `appdeveloper` пускаємо в панель лише з одним розділом (інакше рішення 2 «змінює в адмінці»
   не виконати). Відкат — прибрати `RoleNames.AppDeveloper` у трьох перевірках входу.
8. «Скасувати» в застосунку лише припиняє очікування й забуває чернетку. Завдання на сервері
   добігає, і push про нього все одно прийде (сервер не знає про скасування); дотик покаже
   «Результат цієї зйомки на телефоні не знайдено». Маршруту скасування на сервері не робив.
9. Чернетка розпізнавання — у `SharedPreferences` (один запис, живе 30 хв), а не в локальній
   базі: без зміни схеми локальної бази.
10. `Encryption:LookupKey` для сервісів необов'язковий: без нього пошук кидає виняток, а не
    рахує інший хеш. Сервісу розпізнавання все одно передаємо `Encryption:Key` (вимога контексту
    бази).
11. Сирий SQL для `SKIP LOCKED` — виняток із правила «лише EF» у CLAUDE.md (параметризований).

### (D) Додатково — зроблено частково
- **U4 — зроблено** (Flutter `ce2255f`): `SearchPickerField` — вибір інструмента на
  підтвердженні (пошук за серійним номером) і отримувача передачі (за іменем); аркуш із
  `ListView.builder`, 500 варіантів будуються ліниво (тест). **Змінено наявні тести**
  `stage2_flows_test`, `stage3_flows_test`, `demo_test`, `offline_test`: вони відкривали
  `DropdownButtonFormField`, а тепер — новий віджет (нова семантика U4); подальші кроки ті самі.
- **U6 — зроблено** (Flutter `1954932`): «Історія» — `ListView.builder`, заголовки днів,
  порції по 100 з кнопкою «Показати ще (лишилось N)»; `cacheWidth` для мініатюр, фото на
  зйомці й фото пошкодження. Заміру «2000 записів плавно» в release-профілі не робив (лише тест
  на порції).
- **U5 — частково** (Flutter `3cdd372`): одна смужка стану з найважливішим (В9), порожній стан зі
  значком і дією («Мої інструменти» → «Взяти інструмент»). Плейсхолдери замість кружечка — **не
  зроблено**. Час останньої синхронізації в «Черзі» вже був.
- **U7 — зроблено** (адмінка `1b264ec`): на екрані < 600 px «Інструменти» й «Техніка»
  показуються картками, «Працівники» й «Локації» — стовпчиком (`SimpleList`); вибір вигляду для
  широкого екрана не губиться. Тест хука. **Скріншотів 390/768/1280 не робив**: панелі потрібен
  вхід у живий API, а його я не чіпав.
- **U9** — неможливо без людини: чекліст `docs/manual-check.md` (`6627d6d`).
- Не робилося: U8 (великий шрифт, темна тема, решта «бажано»), В1.

### Підсумок тестів наприкінці
| Репозиторій | Було | Стало |
|---|---|---|
| Сервер `dotnet test -c Release` | 166 | 203 (усі зелені) |
| Flutter `flutter test` / `test_a11y` / `analyze` | 148 / 12 / чисто | 168 / 12 / чисто; debug-APK збирається |
| Адмінка `vitest` / `test:a11y` / `lint` / `build` | 77 / 4 / 0 помилок | 90 / 4 / 0 помилок (5 старих попереджень) / успішно |

## Відкриті питання

1. **«42 с»** — не перевірено: у `logs/api.log` замірів розпізнавання немає, телефона не було.
   Тепер сервіс розпізнавання пише в лог «Завдання succeeded за N мс» (лише виклик Gemini), а
   повний час дає пункт 1.9 у `docs/manual-check.md`.
2. Чи потрібен маршрут скасування завдання на сервері (щоб після «Скасувати» не приходив push)?
3. Чи бачить `appdeveloper` назви компаній (зараз — так: id + назва) і чи пускати його в панель
   на хостингу кодом із телефона (зараз — так).
4. Сторінка «Невдалі завдання» (`dead`/`failed`) в адмінці — не робилася (план: «за бажанням»).
5. В1 (відстань до локації, «Оновити геопозицію», вибір локації зі списку) — потрібне рішення.
6. Банер підписки для `appdeveloper` у панелі — не перевірено, як виглядає.
7. Перед злиттям: тестовий compose-проєкт `toolsnap-overnight-test` (контейнери й томи)
   лишився зупиненим — прибрати `docker compose -p toolsnap-overnight-test down -v` із теки
   `ToolSnap`, коли не потрібен (я нічого не видаляв).
