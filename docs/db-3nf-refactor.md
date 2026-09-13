# Приведення БД до 3НФ: усунення дублюючих зв'язків і колонок

Дата: 2026-09-11
Було: міграції по `20260712195655_AddCompanyMultiTenancy` включно (18 таблиць).
Стало: **реалізовано в коді** + міграції `NormalizeSchemaTo3NF` і `ExtractFileMetadata`.
Цільова схема: `toolsnap_schema.dbml`.
Попередній аудит нормалізації: `docs/db-normalization-audit.md` (до мультитенантності).

> **Статус.** Кроки 1-5 плану виконані в серверній частині (Domain/EF/Application/Api),
> рішення сховища зобов'язань доповнене повним життєвим циклом. Крок 6 (PostGIS)
> свідомо відкладено. Міграції **згенеровані й компілюються, але не застосовані**:
> локальний PostgreSQL під час роботи був недоступний, тому перший запуск варто
> робити на копії БД (`dotnet ef migrations script` наведено нижче).

---

## 1. Резюме

| Що | Скільки |
|---|---|
| FK-ребер у поточній схемі | 43 (28 предметних + 15 × `company_id`) |
| З них **надлишкових** (той самий факт уже досяжний іншим шляхом) | **18** |
| Колонок до видалення | **21** = 18 FK + `assigned_at` + 2 × `original_name` |
| «Ромбів» (циклів дублювання) у графі зв'язків: до → після | **18 → 0** |
| Таблиць у схемі: до → після | 18 → 19 (додано `files`) |

Головне джерело циклів — не інструменти, а `company_id`: 15 таблиць мають власний FK
на `companies`, хоча компанія вже однозначно виводиться через батьківську таблицю.
Кожна така колонка малює на діаграмі зайве ребро й утворює цикл
(`tool_photos → companies` + `tool_photos → tools → companies`).

---

## 2. Формальна підстава

Таблиця в 3НФ, якщо жоден неключовий атрибут не залежить транзитивно від ключа.
Скрізь далі використовується та сама схема доведення:

> `tool_photos.id → tool_id` (ключ визначає FK) і `tool_id → tools.company_id`
> (FK визначає атрибут батька), отже `id → company_id` **транзитивно** через
> неключовий `tool_id` ⇒ `tool_photos.company_id` порушує 3НФ.

1НФ і 2НФ виконуються для всієї схеми тривіально: усі колонки атомарні, складених
первинних ключів немає (усі PK — сурогатні `uuid`), тому часткових залежностей не буває.
Отже вся робота — це 3НФ.

---

## 3. Колонки до видалення

### 3.1. Каталог інструментів (`tools`, `detected_tools`)

| Колонка | Транзитивна залежність | Звідки брати натомість |
|---|---|---|
| `tools.brand_id` | `id → model_id → models.brand_id` | `join models on models.id = tools.model_id` |
| `tools.tool_type_id` | `id → model_id → models.tool_type_id` | те саме (`ix_models_type_brand` покриває фільтр) |
| `detected_tools.brand_id` | `id → model_id → models.brand_id` | `join models` |
| `detected_tools.tool_type_id` | `id → model_id → models.tool_type_id` | `join models`; сире розпізнане — у `type_text` |

Ромби, що зникають: `tools → brands` ✗ + `tools → models → brands` ✓;
`tools → tool_types` ✗ + `tools → models → tool_types` ✓ (і те саме для `detected_tools`).
Гілка каталогу стає деревом: `brands, tool_types → models → tools`.

**Умова, без якої це не працює:** `tools.model_id` має стати `NOT NULL`
(зараз nullable — тоді тип інструмента без моделі просто нізвідки взяти).
Рішення: для кожного `tool_type` сидиться узагальнена модель
(бренд `generic`, назва `"<тип> (generic)"`); інструмент із нерозпізнаною моделлю
посилається на неї. `models.brand_id` і `models.tool_type_id` — `NOT NULL`.

**Наслідок для детекції:** `detected_tools` більше не має FK на `tool_types`/`brands`.
Сира відповідь Gemini зберігається як текст (`type_text`, `brand_text`, `model_text`),
а єдиний «зарезолвлений» зв'язок — `model_id` (nullable). Черга нерозпізнаного —
`WHERE model_id IS NULL`. `ModelMatcher` фільтрує кандидатів за текстом типу/бренду,
а не за FK.

### 3.2. Операції (`tool_transfers`, `tool_liabilities`)

| Колонка | Транзитивна залежність | Натомість |
|---|---|---|
| `tool_transfers.tool_id` | `id → tool_assignment_id → tool_assignments.tool_id` | join через призначення |
| `tool_liabilities.tool_id` | те саме | join через призначення |
| `tool_liabilities.assigned_at` | `id → tool_assignment_id → tool_assignments.taken_at` | join через призначення |

Зникають ромби `tool_transfers → tools` + `→ tool_assignments → tools`
і такий самий для `tool_liabilities`. Додатковий ефект: зникає клас багів
«передача посилається на один інструмент, а призначення — на інший».

### 3.3. Мультитенантність (`company_id` на 15 таблицях → лишився на 4)

`company_id` лишається **лише там, де він не виводиться** — це корені тенанта:

| Таблиця | Рішення | Підстава |
|---|---|---|
| `users` | **лишити** | корінь: інших FK на tenant-owned немає |
| `tools` | **лишити** | корінь гілки інвентаря |
| `photo_sessions` | **лишити** | корінь гілки детекції (сесія не має tenant-owned батька) |
| `locations` | **лишити** | корінь: склад/двір належить компанії, іншого шляху до `companies` немає |
| `brigades`, `work_sites` | **лишити** | корені маркетплейсу (ще не реалізовані) |
| `tool_photos` | видалити | `→ tools.company_id` |
| `tool_assignments` | видалити | `→ tools.company_id` (і `→ users.company_id`) |
| `tool_transfers` | видалити | `→ tool_assignments → tools` |
| `tool_liabilities` | видалити | `→ tool_assignments → tools` |
| `detected_tools` | видалити | `→ photo_sessions.company_id` |
| `photos_for_detection` | видалити | `→ photo_sessions.company_id` |
| `brands`, `models`, `tool_types`, `tool_statuses`, `location_types` | видалити | **не 3НФ, а рішення про глобальний каталог** — див. нижче |

Останній рядок — не наслідок нормалізації, а бізнес-рішення: довідники стають
спільними для всіх компаній (як і планувалось у `toolsnap_schema.dbml`).
Формально `brands.company_id` 3НФ не порушує (іншого шляху до `companies` немає) —
його прибирають, бо «Bosch» не має бути 20 разів у 20 компаніях. Це єдина зміна
в цьому списку, яку треба свідомо затвердити: унікальність `title` стає глобальною,
а не по компанії.

**Ціна:** RLS/`HasQueryFilter` для дочірніх таблиць більше не порівнює власну колонку,
а працює через `EXISTS`-join до кореня. `ITenantOwned` лишається тільки на
`User`, `Tool`, `Location`, `PhotoSession` (+ маркетплейс), узагальнений цикл в
`ApplicationDbContext.OnModelCreating` переписується на два випадки:
корінь (пряме порівняння) і дочірня таблиця (join).

### 3.4. Файли (`tool_photos`, `photos_for_detection`)

`original_name` зберігається двічі (у двох таблицях), а шлях до файлу щоразу
збирається в коді (`GetFilePath()`) з `Id` + розширення `original_name`.
Натомість — одна таблиця `files(storage_key, original_name, content_type, size_bytes)`,
а `tool_photos.file_id` / `photos_for_detection.file_id` — `unique` FK на неї (1:1).
Видаляються: `tool_photos.original_name`, `photos_for_detection.original_name`.

### 3.5. Координати: один факт — одна колонка

`latitude` + `longitude` (по парі в `users`, `locations`, `photo_sessions`) →
одна колонка `geog geography(Point,4326)` + GiST-індекс. Це прибирає
двоколонкове представлення одного факту і замінює Haversine в пам'яті на `ST_DWithin`.
Потребує PostGIS і пакета `NetTopologySuite` (зараз у проєкті його немає) —
тому це **окремий крок**, не блокує решту.

**Окремо — дублювання даних, а не схеми:** `ToolWithAssignmentService` копіює
`location.Latitude/Longitude` у `photo_sessions`, тобто в сесії лежить копія координат
локації. Координати сесії мають бути реальним GPS пристрою; інакше колонку треба
прибрати зовсім і брати координати через `tool_assignments.taken_location_id`.

---

## 4. Що НЕ є дублем (навмисні знімки)

Ці колонки виглядають як дублі, але видаляти їх **не можна** — джерело змінюється
в часі, а знімок має лишитись незмінним:

| Колонка | Чому не виводиться |
|---|---|
| `tool_liabilities.user_id` | `tool_assignments.user_id` перезаписується при передачі інструмента (`AcceptToolTransferCommand` → `assignment.Transfer(newUserId)`), а відповідальність лишається за тим, хто її взяв |
| `tool_liabilities.price_at_assignment`, `currency` | `tools.price` змінюється при переоцінці |
| `tool_transfers.from_user_id` | власник на момент ініціації; після прийняття передачі `assignment.user_id` вже інший |
| `detected_tools.type_text / brand_text / model_text` | сира відповідь ШІ; не те саме, що зарезолвлений `model_id` |
| `tool_assignments.taken_location_id` / `returned_location_id` | місце видачі й місце повернення — різні факти, обидва потрібні |

Так само лишаються паралельні ребра з різними ролями
(`taken_`/`returned_detected_tool_id`, `from_`/`to_user_id`) — це не дублі,
а дві різні ролі однієї сутності.

Після чистки в графі лишаються два місця, де два шляхи сходяться на одній таблиці,
але несуть **різні** факти (тому це не цикл дублювання, а звичайний join;
узгодженість тримає інваріант у хендлері):

- `tool_assignments → tools → companies` vs `tool_assignments → users → companies`
  — інваріант: інструмент видається лише працівнику компанії-власника;
- `tool_assignments → detected_tools → models` vs `tool_assignments → tools → models`
  — інваріант: розпізнана модель = модель зіставленого інструмента.

---

## 5. План міграції (порядок важливий)

1. **Каталог.** Засідити `brand "generic"` + узагальнену модель на кожен `tool_type`;
   backfill `models.brand_id`/`models.tool_type_id` (`NOT NULL`);
   backfill `tools.model_id` (узагальнена модель за поточним `tool_type_id`);
   `ALTER ... SET NOT NULL`; `DROP COLUMN tools.brand_id, tools.tool_type_id`.
2. **Детекція.** Додати `type_text`/`brand_text` і перелити в них назви з
   `tool_types`/`brands`; `DROP COLUMN detected_tools.tool_type_id, brand_id`.
3. **Операції.** `DROP COLUMN tool_transfers.tool_id`,
   `tool_liabilities.tool_id`, `tool_liabilities.assigned_at`.
4. **Тенант.** Спочатку переписати `OnModelCreating` (фільтри через `EXISTS`),
   потім `DROP COLUMN company_id` на 10 дочірніх таблицях; довідники — окремою
   міграцією разом зі зміною унікальних індексів на глобальні.
5. **Файли.** Створити `files`, перелити метадані, додати `file_id`,
   `DROP COLUMN original_name`.
6. **PostGIS (опційно, окремо).** `CREATE EXTENSION postgis`, `NetTopologySuite`,
   `geog` + GiST, backfill із lat/lng, `DROP COLUMN latitude, longitude`.

Кроки 1–3 незалежні одне від одного; крок 4 — найбільший за обсягом коду
(зачіпає `ApplicationDbContext`, усі `*Configurations`, репозиторії й запити).

## 6. Що зламається в коді (оцінка)

| Крок | Файли, що змінюються |
|---|---|
| 1–2 | `Tool`, `DetectedTool`, `Model` + їх `*Configurations`, `CreateToolCommand(+WithAssignment)`, `CreateDetectedTool(s)Command` + валідатори, `ToolDto`/`DetectedToolDto`, `ToolsController`, `ModelMatcher`/`GeminiService`, клієнти (MAUI-форма створення інструмента, react-admin ресурси `tools`/`detected-tools`) |
| 3 | `ToolTransfer`, `ToolLiability` + конфігурації, `CreateToolAssignment(s)Command`, `*ToolTransferCommand`, DTO та контролери |
| 4 | `ITenantOwned` (лишається на 3 сутностях), `ApplicationDbContext.OnModelCreating`, 15 `*Configurations`, унікальні індекси довідників |
| 5 | `LocalFileStorage`, `ToolPhoto`, `PhotoForDetection`, команди завантаження фото |


---

## 7. Що фактично зроблено в коді

### 7.1. Каталог (кроки 1-2)

- `Model` отримав `BrandId` і `ToolTypeId` як **NOT NULL** та прапорець `IsGeneric`.
- `Tool` має тільки `ModelId` (**NOT NULL**); `ToolTypeId`/`BrandId` лишились як
  обчислювані проєкції через `Model` (щоб DTO і API-контракт не змінились).
- `DetectedTool`: замість FK на типи/бренди - `ModelId` + сирі `TypeText`,
  `BrandText`, `ModelText`.
- Новий сервіс [`IModelResolver`](../src/Application/Common/Interfaces/Services/IModelResolver.cs)
  - єдина точка, де (тип, бренд, модель) перетворюються на `ModelId`: перевіряє
  узгодженість моделі з присланим типом/брендом, а за відсутності моделі
  знаходить або створює узагальнену (`is_generic`) модель типу під брендом
  `generic`. Ним користуються `CreateToolCommand`, `UpdateToolCommand`,
  `CreateDetectedToolCommand`, `CreateDetectedToolsCommand`.
- Запити `ToolsQueries`/`DetectedToolQueries` фільтрують за типом/брендом через
  `Include(t => t.Model)`, а не за власними колонками.
- **Контракт API збережено**: клієнти й далі шлють `toolTypeId`/`brandId`/`modelId`,
  сервер сам зводить їх до моделі. У відповідях `toolTypeId`/`brandId` стали
  nullable (беруться з моделі), у `DetectedToolDto` додані `typeText`,
  `brandText`, `modelText`, `isGenericModel`.
- `CreateModelDto`/`UpdateModelDto` тепер вимагають `brandId` і `toolTypeId`
  (це єдина ламна зміна контракту - адмін-панель треба оновити).

### 7.2. Операції (крок 3)

- `ToolTransfer.ToolId` і `ToolLiability.ToolId`/`AssignedAt` прибрано;
  запити за інструментом ідуть join-ом через призначення.

### 7.3. Матеріальна відповідальність - повний цикл

- `ToolLiabilityStatus`: `Open → Returned | Transferred | Damaged | Lost`,
  `Damaged/Lost → Compensated | WrittenOff`; додані `CompensationAmount` і `Note`.
- Повернення з пошкодженням: `POST /tool-assignments/{id}/return` з
  `damaged: true` + `compensationAmount`/`damageNote` - призначення
  закривається, зобов'язання лишається **відкритим боргом**.
- Передача інструмента більше не лишає борг на старому носії:
  `AcceptToolTransferCommand` закриває старе зобов'язання як `Transferred` і
  відкриває нове на нового працівника з актуальною ціною (це виправляє баг,
  описаний у розділі 4).
- Нові ендпоінти (`ToolValuationsController`):
  `PATCH /tool-valuations/liabilities/{id}/damaged|lost|compensate|write-off`,
  `GET /tool-valuations/liabilities/debts`,
  `GET /tool-valuations/liabilities/worker/{userId}/debts`,
  `GET /tool-valuations/worker/{userId}/debt`.

### 7.4. Тенант (крок 4)

- `ITenantOwned` лишився на `User`, `Tool`, `Location`, `PhotoSession` - це
  корені володіння, їхній `company_id` нізвідки не виводиться.
- `company_id` прибрано з 11 таблиць. Для дочірніх (`tool_photos`,
  `tool_assignments`, `tool_transfers`, `tool_liabilities`, `detected_tools`,
  `photos_for_detection`) ізоляція тепер будується через навігацію у
  `ApplicationDbContext.OnModelCreating` (`e.Tool!.CompanyId == CurrentCompanyId`
  тощо).
- Довідники (`brands`, `models`, `tool_types`, `tool_statuses`, `location_types`)
  стали глобальними; унікальність назви - теж глобальна.
  **Це бізнес-рішення**: каталог спільний для всіх компаній.

### 7.5. Файли (крок 5)

- Нова таблиця `files` (`StoredFile`): `storage_key`, `original_name`,
  `content_type`, `size_bytes`, `created_at`.
- `tool_photos.file_id` і `photos_for_detection.file_id` - **unique** FK (1:1);
  `original_name` і метод `GetFilePath()` прибрані, шлях тепер зберігається, а
  не обчислюється щоразу.
- Ключ сховища будується за старою схемою (`tools/{toolId}/{fileId}{ext}`,
  `detections/{sessionId}/{fileId}{ext}`), а міграція проставляє наявним рядкам
  їхні історичні шляхи - **вже завантажені файли лишаються доступними**.

## 8. Міграції: що в них усередині

`20260911184210_NormalizeSchemaTo3NF` - окрім згенерованих EF операцій, містить
ручний перенос даних (EF цього не вміє):

1. злиття дублів довідників між компаніями за назвою + перенаправлення всіх FK;
2. тимчасові таблиці зі знімком колонок, які видаляються
   (`_mig_tool_cat`, `_mig_det_cat`, `_mig_model_type`);
3. створення бренду `generic`, типу `unknown` і узагальнених моделей;
4. заповнення `models.tool_type_id`/`brand_id`, `tools.model_id`,
   `detected_tools.model_id` та текстових полів детекцій;
5. злиття дублів моделей за новим ключем (бренд, тип, назва);
6. `status = Returned` для вже закритих зобов'язань.

> EF автоматично згенерував `RenameColumn(models.company_id → tool_type_id)` -
> це помилка автогенерації (у колонці лежать id компаній), у міграції вона
> замінена на drop + add + backfill.

`20260911185519_ExtractFileMetadata` - створює `files`, переносить у неї
`original_name` з обох таблиць фото і проставляє історичні `storage_key`.

**Перед застосуванням:** зробіть дамп і прогоніть на копії:

```
dotnet ef migrations script 20260712195655_AddCompanyMultiTenancy --project src/Infrastructure --startup-project src/Api -o normalize.sql
```

## 9. Що лишилось незробленим (свідомо)

| Пункт | Чому |
|---|---|
| PostGIS `geog` замість `latitude/longitude` | окреме рішення користувача: «потім»; потрібні `CREATE EXTENSION postgis` і пакет `NetTopologySuite` |
| `currency` на `tools`/`tool_liabilities` | не питання нормалізації; зачіпає грошові контракти всіх клієнтів |
| Аудит (`created_by`, `updated_at`, `updated_by`), soft delete, `row_version` | великий окремий крок; у схемі лишається планом |
| Маркетплейс (`work_sites`, `object_tasks`, `brigades`, ...) | ще не реалізований у коді взагалі |
| Клієнти (MAUI, react-admin) | завдання було «серверна частина»; ламається лише форма моделей (обов'язкові бренд+тип) і nullable `toolTypeId` у відповідях |
| Запуск міграцій і тестів | локальний PostgreSQL недоступний під час роботи |
