# API

Повний опис полів — Swagger UI (`/swagger`, лише в середовищі `Development`). Тут — домовленості й права.

Машинний опис усіх маршрутів і форм даних — [openapi.json](openapi.json). З ним панель і застосунок звіряють свої
підроблені відповіді в тестах. Після зміни маршруту чи DTO оновіть файл, інакше `ApiSchemaTests` не пройде:

```bash
UPDATE_OPENAPI=1 dotnet test --filter ApiSchemaTests
```

## Домовленості

- **Вхід.** `POST /auth/login` повертає токен доступу; далі `Authorization: Bearer …`. Токен оновлює `POST /auth/refresh`: застосунок
  надсилає токен оновлення в тілі, панель тримає його в httpOnly cookie. `401` означає «онови токен» — зокрема після зміни ролі.
- **Компанія** визначається лише токеном. Чужий запис відповідає `404`, ніби його немає.
- **Відмова:** `{"code", "params", "message"}`. Коди — [error-codes.json](error-codes.json), `message` — українською.
  Відмова `validation_failed` має ще `fields`: `[{"field": "title", "rule": "too_long", "params": {"max": "100"}}]`. Правила:
  `required`, `too_long`, `too_short`, `range`, `format`, `invalid`.
- **Статуси:** `400` некоректні дані, `401` немає сесії, `402` не оплачено підписку, `403` немає права, `404` немає запису чи модуля,
  `409` конфлікт стану, `429` забагато спроб або вичерпано денний ліміт ШІ.
- **Порції списків** — за бажанням: `?_from=0&_take=50&_sort=takenAt&_order=DESC&q=…` і фільтри за полями. Скільки всього — у
  `Content-Range`. Без `_take` приходить увесь список.
- **Стиснення:** `Accept-Encoding: br` або `gzip`. Відповіді з токенами, кодами й паролями не стискаються.
- **Довідники** мають `ETag`: із `If-None-Match` незмінений довідник відповідає `304` без тіла.
- **Телефон** працює через `POST /sync` ([offline.md](offline.md)). Час — ISO 8601 в UTC, дробова частина — через крапку.
- **Додаткові заголовки** — лише для розробника застосунку: `X-Developer-Company` (доступ, який дав власник компанії) і
  `X-Showcase-User` ([showcase.md](showcase.md)).

## Хто що може викликати

«Будь-хто» — будь-який працівник зі своєю сесією; чужі особисті дані він не бачить. «Адміністрація» — власник компанії і адміністратор.
«Довідники» — вони ж і розробник: кожен змінює лише свої записи. Розробник без наданого доступу бачить тільки власні маршрути й довідники.
Таблицю звіряє з сервером тест `RouteAccessTests`.

### action-types

| Метод | Маршрут | Хто |
|---|---|---|
| GET | `/action-types` | будь-хто |
| POST | `/action-types` | розробник |
| GET | `/action-types/by-title/{title}` | будь-хто |
| DELETE | `/action-types/{id}` | розробник |
| GET | `/action-types/{id}` | будь-хто |
| PUT | `/action-types/{id}` | розробник |

### attention-flags

| Метод | Маршрут | Хто |
|---|---|---|
| GET | `/attention-flags` | адміністрація |
| GET | `/attention-flags/evidence/{subjectType}/{subjectId}` | адміністрація |
| PATCH | `/attention-flags/{id}/review` | адміністрація |

### auth

| Метод | Маршрут | Хто |
|---|---|---|
| POST | `/auth/admin-login/complete` | без входу |
| POST | `/auth/admin-login/lookup` | адміністрація |
| GET | `/auth/admin-login/methods` | без входу |
| POST | `/auth/admin-login/request` | без входу |
| POST | `/auth/admin-login/{id}/approve` | адміністрація |
| POST | `/auth/admin-login/{id}/deny` | адміністрація |
| PUT | `/auth/company-language` | власник компанії |
| POST | `/auth/login` | без входу |
| GET | `/auth/preferences` | будь-хто |
| PUT | `/auth/preferences` | будь-хто |
| GET | `/auth/profile` | будь-хто |
| DELETE | `/auth/profile/photo` | будь-хто |
| GET | `/auth/profile/photo` | будь-хто |
| POST | `/auth/profile/photo` | будь-хто |
| POST | `/auth/refresh` | без входу |
| POST | `/auth/register` | без входу |
| POST | `/auth/revoke` | без входу |

### brands

| Метод | Маршрут | Хто |
|---|---|---|
| GET | `/brands` | будь-хто |
| POST | `/brands` | довідники |
| DELETE | `/brands/{id}` | довідники |
| GET | `/brands/{id}` | будь-хто |
| PUT | `/brands/{id}` | довідники |

### contours

| Метод | Маршрут | Хто |
|---|---|---|
| GET | `/contours` | будь-хто |
| POST | `/contours` | розробник |
| PUT | `/contours/tool-types/{toolTypeId}` | адміністрація |
| PUT | `/contours/vehicle-categories/{categoryId}` | адміністрація |
| DELETE | `/contours/{id}` | розробник |

### damage-reports

| Метод | Маршрут | Хто |
|---|---|---|
| GET | `/damage-reports` | будь-хто |
| POST | `/damage-reports` | будь-хто |
| GET | `/damage-reports/open` | будь-хто |
| GET | `/damage-reports/{id}` | адміністрація |
| POST | `/damage-reports/{id}/acknowledge` | будь-хто |
| GET | `/damage-reports/{id}/comparisons` | адміністрація |
| POST | `/damage-reports/{id}/comparisons` | адміністрація |
| PATCH | `/damage-reports/{id}/decide` | адміністрація |
| GET | `/damage-reports/{id}/invoice` | будь-хто |
| POST | `/damage-reports/{id}/invoice` | будь-хто |

### detected-tools

| Метод | Маршрут | Хто |
|---|---|---|
| GET | `/detected-tools` | адміністрація |
| POST | `/detected-tools` | будь-хто |
| POST | `/detected-tools/batch` | будь-хто |
| DELETE | `/detected-tools/{id}` | адміністрація |
| GET | `/detected-tools/{id}` | адміністрація |

### detection-jobs

| Метод | Маршрут | Хто |
|---|---|---|
| GET | `/detection-jobs/{id}` | будь-хто |
| PATCH | `/detection-jobs/{id}/cancel` | будь-хто |

### developer

| Метод | Маршрут | Хто |
|---|---|---|
| GET | `/developer/companies` | розробник |
| POST | `/developer/companies/{companyId}/enter` | розробник |
| POST | `/developer/redeem` | розробник |
| GET | `/developer/requests` | розробник |
| PATCH | `/developer/requests/{id}` | розробник |
| GET | `/developer/requests/{id}/file` | розробник |

### developer-access

| Метод | Маршрут | Хто |
|---|---|---|
| GET | `/developer-access` | власник компанії |
| POST | `/developer-access` | власник компанії |
| GET | `/developer-access/tree` | власник компанії |
| DELETE | `/developer-access/{id}` | власник компанії |

### developer-requests

| Метод | Маршрут | Хто |
|---|---|---|
| GET | `/developer-requests` | адміністрація |
| POST | `/developer-requests` | адміністрація |
| GET | `/developer-requests/{id}/file` | адміністрація |

### edit-policy

| Метод | Маршрут | Хто |
|---|---|---|
| GET | `/edit-policy` | будь-хто |
| PUT | `/edit-policy` | адміністрація |

### email-change

| Метод | Маршрут | Хто |
|---|---|---|
| GET | `/email-change/confirm` | без входу |
| POST | `/email-change/confirm` | без входу |

### fleet-stats

| Метод | Маршрут | Хто |
|---|---|---|
| GET | `/fleet-stats` | адміністрація |

### fuel-logs

| Метод | Маршрут | Хто |
|---|---|---|
| GET | `/fuel-logs` | будь-хто |
| POST | `/fuel-logs` | будь-хто |
| GET | `/fuel-logs/pending` | адміністрація |
| GET | `/fuel-logs/{id}` | будь-хто |
| PATCH | `/fuel-logs/{id}/approve` | адміністрація |
| GET | `/fuel-logs/{id}/receipt` | будь-хто |
| PATCH | `/fuel-logs/{id}/reject` | адміністрація |

### import

| Метод | Маршрут | Хто |
|---|---|---|
| GET | `/import/schemas` | адміністрація |
| POST | `/import/{type}/commit` | адміністрація |
| POST | `/import/{type}/preview` | адміністрація |

### languages

| Метод | Маршрут | Хто |
|---|---|---|
| GET | `/languages` | без входу |

### location-types

| Метод | Маршрут | Хто |
|---|---|---|
| GET | `/location-types` | будь-хто |
| POST | `/location-types` | довідники |
| DELETE | `/location-types/{id}` | довідники |
| GET | `/location-types/{id}` | будь-хто |
| PUT | `/location-types/{id}` | довідники |

### locations

| Метод | Маршрут | Хто |
|---|---|---|
| GET | `/locations` | будь-хто |
| POST | `/locations` | адміністрація |
| GET | `/locations/nearest` | будь-хто |
| DELETE | `/locations/{id}` | адміністрація |
| GET | `/locations/{id}` | будь-хто |
| PUT | `/locations/{id}` | адміністрація |
| PATCH | `/locations/{id}/activate` | адміністрація |
| PATCH | `/locations/{id}/deactivate` | адміністрація |

### models

| Метод | Маршрут | Хто |
|---|---|---|
| GET | `/models` | будь-хто |
| POST | `/models` | довідники |
| DELETE | `/models/{id}` | довідники |
| GET | `/models/{id}` | будь-хто |
| PUT | `/models/{id}` | довідники |

### modules

| Метод | Маршрут | Хто |
|---|---|---|
| GET | `/modules` | будь-хто |
| PUT | `/modules/{module}` | власник компанії |

### overdue-report

| Метод | Маршрут | Хто |
|---|---|---|
| GET | `/overdue-report` | адміністрація |

### photo-checks

| Метод | Маршрут | Хто |
|---|---|---|
| GET | `/photo-checks` | адміністрація |
| PATCH | `/photo-checks/{id}/decide` | адміністрація |

### photo-sessions

| Метод | Маршрут | Хто |
|---|---|---|
| GET | `/photo-sessions` | адміністрація |
| POST | `/photo-sessions` | будь-хто |
| DELETE | `/photo-sessions/{id}` | адміністрація |
| GET | `/photo-sessions/{id}` | адміністрація |

### photo-types

| Метод | Маршрут | Хто |
|---|---|---|
| GET | `/photo-types` | будь-хто |
| POST | `/photo-types` | розробник |
| DELETE | `/photo-types/{id}` | розробник |
| GET | `/photo-types/{id}` | будь-хто |
| PUT | `/photo-types/{id}` | розробник |

### photos-for-detection

| Метод | Маршрут | Хто |
|---|---|---|
| GET | `/photos-for-detection` | адміністрація |
| POST | `/photos-for-detection` | будь-хто |
| POST | `/photos-for-detection/detect/{sessionId}` | будь-хто |
| GET | `/photos-for-detection/session/{sessionId}/files` | будь-хто |
| DELETE | `/photos-for-detection/{id}` | адміністрація |
| GET | `/photos-for-detection/{id}` | адміністрація |

### rentals

| Метод | Маршрут | Хто |
|---|---|---|
| GET | `/rentals` | адміністрація |
| POST | `/rentals` | адміністрація |
| GET | `/rentals/{id}` | адміністрація |
| POST | `/rentals/{id}/cancel` | адміністрація |
| POST | `/rentals/{id}/close` | адміністрація |
| POST | `/rentals/{id}/items/{itemId}/handover` | адміністрація |
| GET | `/rentals/{id}/items/{itemId}/photos/{kind}` | адміністрація |
| POST | `/rentals/{id}/items/{itemId}/return` | адміністрація |
| POST | `/rentals/{id}/payments` | адміністрація |

### renters

| Метод | Маршрут | Хто |
|---|---|---|
| GET | `/renters` | адміністрація |
| POST | `/renters` | адміністрація |

### roles

| Метод | Маршрут | Хто |
|---|---|---|
| GET | `/roles` | довідники |
| POST | `/roles` | розробник |
| DELETE | `/roles/{id}` | розробник |
| GET | `/roles/{id}` | довідники |
| PUT | `/roles/{id}` | розробник |

### showcase

| Метод | Маршрут | Хто |
|---|---|---|
| POST | `/showcase` | розробник |
| POST | `/showcase/reset` | розробник |

### statistics

| Метод | Маршрут | Хто |
|---|---|---|
| GET | `/statistics/company` | адміністрація |
| GET | `/statistics/events` | адміністрація |
| GET | `/statistics/locations` | адміністрація |
| GET | `/statistics/rentals` | адміністрація |
| GET | `/statistics/work-time` | адміністрація |
| GET | `/statistics/workers` | адміністрація |
| GET | `/statistics/workers/{userId}` | адміністрація |

### subscription

| Метод | Маршрут | Хто |
|---|---|---|
| GET | `/subscription` | будь-хто |
| POST | `/subscription/pay` | власник компанії |

### sync

| Метод | Маршрут | Хто |
|---|---|---|
| POST | `/sync` | будь-хто |
| GET | `/sync/problems` | адміністрація |
| GET | `/sync/problems/{id}/file` | адміністрація |
| PATCH | `/sync/problems/{id}/resolve` | адміністрація |
| POST | `/sync/review` | без входу |

### system

| Метод | Маршрут | Хто |
|---|---|---|
| GET | `/system/detection-limit` | розробник |
| PUT | `/system/detection-limit` | розробник |
| GET | `/system/detection-limit/companies` | розробник |
| DELETE | `/system/detection-limit/companies/{companyId}` | розробник |
| GET | `/system/detection-limit/companies/{companyId}` | розробник |
| PUT | `/system/detection-limit/companies/{companyId}` | розробник |

### tool-assignments

| Метод | Маршрут | Хто |
|---|---|---|
| GET | `/tool-assignments` | адміністрація |
| POST | `/tool-assignments` | будь-хто |
| POST | `/tool-assignments/batch` | будь-хто |
| POST | `/tool-assignments/batch/return` | будь-хто |
| GET | `/tool-assignments/user/{userId}` | будь-хто |
| GET | `/tool-assignments/user/{userId}/tool/{toolId}/search` | будь-хто |
| GET | `/tool-assignments/user/{userId}/tool/{toolId}/search-active` | будь-хто |
| GET | `/tool-assignments/{id}` | будь-хто |
| PATCH | `/tool-assignments/{id}/cancel` | адміністрація |
| GET | `/tool-assignments/{id}/damage-photo` | будь-хто |
| POST | `/tool-assignments/{id}/damage-photo` | будь-хто |
| PATCH | `/tool-assignments/{id}/due` | будь-хто |
| PATCH | `/tool-assignments/{id}/return` | будь-хто |

### tool-photos

| Метод | Маршрут | Хто |
|---|---|---|
| GET | `/tool-photos` | адміністрація |
| POST | `/tool-photos` | адміністрація |
| GET | `/tool-photos/file` | будь-хто |
| GET | `/tool-photos/tool/{toolId}/cover` | будь-хто |
| GET | `/tool-photos/tool/{toolId}/files` | будь-хто |
| DELETE | `/tool-photos/{id}` | адміністрація |
| GET | `/tool-photos/{id}` | будь-хто |

`cover` і `files` інструмента, `cover` і `file` техніки та `files` зйомки приймають `?thumb=true`: замість оригіналу — JPEG до 400
пікселів. Права ті самі ([ADR 0004](adr/0004-server-thumbnails.md)).

### tool-statuses

| Метод | Маршрут | Хто |
|---|---|---|
| GET | `/tool-statuses` | будь-хто |
| POST | `/tool-statuses` | розробник |
| DELETE | `/tool-statuses/{id}` | розробник |
| GET | `/tool-statuses/{id}` | будь-хто |
| PUT | `/tool-statuses/{id}` | розробник |

### tool-subtypes

| Метод | Маршрут | Хто |
|---|---|---|
| GET | `/tool-subtypes` | будь-хто |
| GET | `/tool-subtypes/{id}` | будь-хто |

### tool-transfers

| Метод | Маршрут | Хто |
|---|---|---|
| GET | `/tool-transfers` | адміністрація |
| POST | `/tool-transfers` | будь-хто |
| GET | `/tool-transfers/initiated-by/{userId}` | будь-хто |
| GET | `/tool-transfers/pending/to/{userId}` | будь-хто |
| GET | `/tool-transfers/received-by/{userId}` | будь-хто |
| GET | `/tool-transfers/tool/{toolId}` | будь-хто |
| GET | `/tool-transfers/{id}` | будь-хто |
| PATCH | `/tool-transfers/{id}/accept` | будь-хто |
| PATCH | `/tool-transfers/{id}/cancel` | будь-хто |
| PATCH | `/tool-transfers/{id}/reject` | будь-хто |

### tool-types

| Метод | Маршрут | Хто |
|---|---|---|
| GET | `/tool-types` | будь-хто |
| POST | `/tool-types` | довідники |
| DELETE | `/tool-types/{id}` | довідники |
| GET | `/tool-types/{id}` | будь-хто |
| PUT | `/tool-types/{id}` | довідники |

### tool-valuations

| Метод | Маршрут | Хто |
|---|---|---|
| GET | `/tool-valuations/inventory` | адміністрація |
| GET | `/tool-valuations/liabilities` | адміністрація |
| POST | `/tool-valuations/liabilities` | адміністрація |
| GET | `/tool-valuations/liabilities/attention` | адміністрація |
| GET | `/tool-valuations/liabilities/debts` | адміністрація |
| GET | `/tool-valuations/liabilities/tool/{toolId}` | адміністрація |
| GET | `/tool-valuations/liabilities/worker/{userId}` | адміністрація |
| GET | `/tool-valuations/liabilities/worker/{userId}/debts` | адміністрація |
| GET | `/tool-valuations/liabilities/worker/{userId}/open` | адміністрація |
| DELETE | `/tool-valuations/liabilities/{id}` | адміністрація |
| PUT | `/tool-valuations/liabilities/{id}` | адміністрація |
| POST | `/tool-valuations/liabilities/{id}/claim` | будь-хто |
| GET | `/tool-valuations/liabilities/{id}/claim/receipt` | будь-хто |
| PATCH | `/tool-valuations/liabilities/{id}/claim/reject` | адміністрація |
| PATCH | `/tool-valuations/liabilities/{id}/compensate` | адміністрація |
| PATCH | `/tool-valuations/liabilities/{id}/damaged` | адміністрація |
| PATCH | `/tool-valuations/liabilities/{id}/lost` | адміністрація |
| PATCH | `/tool-valuations/liabilities/{id}/reject-damage` | адміністрація |
| PATCH | `/tool-valuations/liabilities/{id}/write-off` | адміністрація |
| GET | `/tool-valuations/worker/{userId}` | будь-хто |
| GET | `/tool-valuations/worker/{userId}/debt` | будь-хто |
| GET | `/tool-valuations/worker/{userId}/liabilities` | будь-хто |

### tools

| Метод | Маршрут | Хто |
|---|---|---|
| GET | `/tools` | будь-хто |
| POST | `/tools` | адміністрація |
| GET | `/tools/not-returned/user/{userId}` | будь-хто |
| GET | `/tools/not-returned/user/{userId}/search` | будь-хто |
| GET | `/tools/placements` | будь-хто |
| GET | `/tools/search-any` | будь-хто |
| GET | `/tools/search-available` | будь-хто |
| POST | `/tools/with-assignment` | адміністрація |
| DELETE | `/tools/{id}` | адміністрація |
| GET | `/tools/{id}` | будь-хто |
| PUT | `/tools/{id}` | адміністрація |
| PATCH | `/tools/{id}/change-status` | адміністрація |
| PUT | `/tools/{id}/nickname` | адміністрація |
| GET | `/tools/{toolId}/holders` | будь-хто |

### translations

| Метод | Маршрут | Хто |
|---|---|---|
| DELETE | `/translations/{language}` | розробник |
| GET | `/translations/{language}` | без входу |
| PUT | `/translations/{language}` | розробник |

### users

| Метод | Маршрут | Хто |
|---|---|---|
| GET | `/users` | будь-хто |
| POST | `/users` | адміністрація |
| DELETE | `/users/{id}` | адміністрація |
| GET | `/users/{id}` | будь-хто |
| PUT | `/users/{id}` | будь-хто |
| PATCH | `/users/{id}/activate` | адміністрація |
| PATCH | `/users/{id}/change-password` | будь-хто |
| PATCH | `/users/{id}/confirm-email` | адміністрація |
| PATCH | `/users/{id}/deactivate` | адміністрація |
| DELETE | `/users/{id}/email-change` | будь-хто |
| GET | `/users/{id}/email-change` | будь-хто |
| POST | `/users/{id}/email-change` | будь-хто |
| POST | `/users/{id}/email-change/resend` | будь-хто |
| PATCH | `/users/{id}/fcm-token` | будь-хто |
| POST | `/users/{id}/reset-password` | адміністрація |
| GET | `/users/{id}/sessions` | будь-хто |
| DELETE | `/users/{id}/sessions/{sessionId}` | будь-хто |

### vehicle-assignments

| Метод | Маршрут | Хто |
|---|---|---|
| GET | `/vehicle-assignments` | будь-хто |
| POST | `/vehicle-assignments` | будь-хто |
| GET | `/vehicle-assignments/user/{userId}` | будь-хто |
| GET | `/vehicle-assignments/vehicle/{vehicleId}/active` | будь-хто |
| GET | `/vehicle-assignments/{id}` | будь-хто |
| PATCH | `/vehicle-assignments/{id}/due` | адміністрація |
| PATCH | `/vehicle-assignments/{id}/return` | будь-хто |

### vehicle-brands

| Метод | Маршрут | Хто |
|---|---|---|
| GET | `/vehicle-brands` | будь-хто |
| POST | `/vehicle-brands` | довідники |
| DELETE | `/vehicle-brands/{id}` | довідники |
| GET | `/vehicle-brands/{id}` | будь-хто |
| PUT | `/vehicle-brands/{id}` | довідники |

### vehicle-categories

| Метод | Маршрут | Хто |
|---|---|---|
| GET | `/vehicle-categories` | будь-хто |
| POST | `/vehicle-categories` | довідники |
| DELETE | `/vehicle-categories/{id}` | довідники |
| GET | `/vehicle-categories/{id}` | будь-хто |
| PUT | `/vehicle-categories/{id}` | довідники |

### vehicle-couplings

| Метод | Маршрут | Хто |
|---|---|---|
| GET | `/vehicle-couplings` | будь-хто |
| POST | `/vehicle-couplings` | будь-хто |
| GET | `/vehicle-couplings/vehicle/{vehicleId}/active` | будь-хто |
| GET | `/vehicle-couplings/{id}` | будь-хто |
| PATCH | `/vehicle-couplings/{id}/uncouple` | будь-хто |

### vehicle-document-types

| Метод | Маршрут | Хто |
|---|---|---|
| GET | `/vehicle-document-types` | будь-хто |
| POST | `/vehicle-document-types` | довідники |
| DELETE | `/vehicle-document-types/{id}` | довідники |
| GET | `/vehicle-document-types/{id}` | будь-хто |
| PUT | `/vehicle-document-types/{id}` | довідники |

### vehicle-documents

| Метод | Маршрут | Хто |
|---|---|---|
| GET | `/vehicle-documents` | будь-хто |
| POST | `/vehicle-documents` | адміністрація |
| GET | `/vehicle-documents/expiring` | адміністрація |
| DELETE | `/vehicle-documents/{id}` | адміністрація |
| GET | `/vehicle-documents/{id}` | будь-хто |
| PUT | `/vehicle-documents/{id}` | адміністрація |

### vehicle-maintenance

| Метод | Маршрут | Хто |
|---|---|---|
| GET | `/vehicle-maintenance` | адміністрація |
| POST | `/vehicle-maintenance` | адміністрація |
| GET | `/vehicle-maintenance/vehicle/{vehicleId}/usage` | будь-хто |
| DELETE | `/vehicle-maintenance/{id}` | адміністрація |
| GET | `/vehicle-maintenance/{id}` | адміністрація |
| PUT | `/vehicle-maintenance/{id}` | адміністрація |

### vehicle-models

| Метод | Маршрут | Хто |
|---|---|---|
| GET | `/vehicle-models` | будь-хто |
| POST | `/vehicle-models` | довідники |
| DELETE | `/vehicle-models/{id}` | довідники |
| GET | `/vehicle-models/{id}` | будь-хто |
| PUT | `/vehicle-models/{id}` | довідники |

### vehicle-photos

| Метод | Маршрут | Хто |
|---|---|---|
| GET | `/vehicle-photos` | будь-хто |
| POST | `/vehicle-photos` | адміністрація |
| GET | `/vehicle-photos/vehicle/{vehicleId}` | будь-хто |
| GET | `/vehicle-photos/vehicle/{vehicleId}/cover` | будь-хто |
| DELETE | `/vehicle-photos/{id}` | адміністрація |
| GET | `/vehicle-photos/{id}/file` | будь-хто |

### vehicle-statuses

| Метод | Маршрут | Хто |
|---|---|---|
| GET | `/vehicle-statuses` | будь-хто |
| POST | `/vehicle-statuses` | розробник |
| DELETE | `/vehicle-statuses/{id}` | розробник |
| GET | `/vehicle-statuses/{id}` | будь-хто |
| PUT | `/vehicle-statuses/{id}` | розробник |

### vehicle-transfers

| Метод | Маршрут | Хто |
|---|---|---|
| GET | `/vehicle-transfers` | будь-хто |
| POST | `/vehicle-transfers` | будь-хто |
| GET | `/vehicle-transfers/{id}` | будь-хто |
| PATCH | `/vehicle-transfers/{id}/accept` | будь-хто |
| PATCH | `/vehicle-transfers/{id}/cancel` | будь-хто |
| PATCH | `/vehicle-transfers/{id}/reject` | будь-хто |

### vehicles

| Метод | Маршрут | Хто |
|---|---|---|
| GET | `/vehicles` | будь-хто |
| POST | `/vehicles` | адміністрація |
| GET | `/vehicles/search` | будь-хто |
| DELETE | `/vehicles/{id}` | адміністрація |
| GET | `/vehicles/{id}` | будь-хто |
| PUT | `/vehicles/{id}` | адміністрація |
| PATCH | `/vehicles/{id}/change-status` | адміністрація |

### work-reports

| Метод | Маршрут | Хто |
|---|---|---|
| GET | `/work-reports` | адміністрація |
| GET | `/work-reports/my` | будь-хто |
| GET | `/work-reports/{id}` | будь-хто |
| PATCH | `/work-reports/{id}` | будь-хто |
| POST | `/work-reports/{id}/comments` | будь-хто |
| GET | `/work-reports/{id}/edits` | будь-хто |
| POST | `/work-reports/{id}/photos` | будь-хто |
| DELETE | `/work-reports/{id}/photos/{photoId}` | будь-хто |
| GET | `/work-reports/{id}/photos/{photoId}` | будь-хто |
| PATCH | `/work-reports/{id}/review` | адміністрація |

### work-shifts

| Метод | Маршрут | Хто |
|---|---|---|
| GET | `/work-shifts` | адміністрація |
| POST | `/work-shifts/manual` | будь-хто |
| GET | `/work-shifts/my` | будь-хто |
| GET | `/work-shifts/{id}` | будь-хто |
| PATCH | `/work-shifts/{id}` | адміністрація |
| GET | `/work-shifts/{id}/edits` | будь-хто |
| PATCH | `/work-shifts/{id}/own` | будь-хто |

