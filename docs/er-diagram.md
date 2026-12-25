# ER-діаграма бази даних

Побудовано за справжньою схемою після всіх міграцій (PostgreSQL). Діаграму поділено за модулями: таблиця, яку докладно
показано в одному розділі, в інших наведена лише назвою. `PK` — первинний ключ, `FK` — зовнішній, `"порожнє"` — поле може
бути порожнім. Розділ показує лише зв'язки між своїми таблицями.

Правила ізоляції компаній — [multitenancy-design.md](multitenancy-design.md), нормалізація — [db-normalization-audit.md](db-normalization-audit.md).

## Компанії та люди

Компанія — корінь ізоляції даних. Сесія живе на кожному пристрої окремо; email, телефон і ідентифікатор push зашифровані.

```mermaid
erDiagram
    companies ||--o{ users : "company_id"
    roles ||--o{ users : "role_id"
    companies |o--o| companies : "showcase_for_company_id"
    users ||--o{ user_sessions : "user_id"
    user_sessions |o--o| user_devices : "session_id"
    users ||--o{ user_devices : "user_id"
    users ||--o{ email_change_requests : "user_id"
    companies {
        uuid id PK
        varchar name
        timestamptz created_at
        varchar language_code
        uuid showcase_for_company_id FK "порожнє"
    }
    users {
        uuid id PK
        varchar full_name
        text email "порожнє"
        bool confirmed_email
        uuid role_id FK
        bool is_active
        varchar password_hash
        timestamptz created_at
        float8 latitude "порожнє"
        float8 longitude "порожнє"
        text fcm_token "порожнє"
        uuid company_id FK
        uuid photo_file_id FK "порожнє"
        varchar email_lookup "порожнє"
        bool must_change_password
        text phone "порожнє"
        varchar phone_lookup "порожнє"
        varchar username "порожнє"
        varchar accent_color "порожнє"
        varchar language_code "порожнє"
        varchar theme "порожнє"
    }
    roles {
        uuid id PK
        varchar title
    }
    user_sessions {
        uuid id PK
        uuid user_id FK
        varchar client
        varchar device_name "порожнє"
        varchar token_hash
        varchar previous_token_hash "порожнє"
        timestamptz created_at
        timestamptz last_used_at
        timestamptz expires_at
        timestamptz revoked_at "порожнє"
        bool disabled
    }
    user_devices {
        uuid id PK
        uuid user_id FK
        uuid session_id FK "порожнє"
        text fcm_token
        timestamptz updated_at
        varchar fcm_lookup "порожнє"
    }
    email_change_requests {
        uuid id PK
        uuid user_id FK
        text new_email
        varchar token_hash
        varchar stamp
        timestamptz created_at
        timestamptz expires_at
        timestamptz closed_at "порожнє"
    }
    admin_login_requests {
        uuid id PK
        varchar code_hash
        varchar secret_hash
        varchar browser
        timestamptz requested_at
        timestamptz expires_at
        varchar status
        uuid approved_by "порожнє"
        timestamptz decided_at "порожнє"
        int4 attempts
    }
```

## Підписка, модулі, доступ розробника

```mermaid
erDiagram
    companies |o--o| companies : "showcase_for_company_id"
    companies ||--o{ payments : "company_id"
    companies ||--o| subscriptions : "company_id"
    companies ||--o{ import_batches : "company_id"
    companies ||--o{ company_modules : "company_id"
    companies ||--o| company_detection_limits : "company_id"
    languages ||--o{ translations : "language_code"
    companies ||--o{ developer_requests : "company_id"
    subscriptions {
        uuid id PK
        uuid company_id FK
        timestamptz active_until
        timestamptz created_at
        timestamptz updated_at
    }
    payments {
        uuid id PK
        uuid company_id FK
        varchar period
        numeric amount
        varchar currency
        varchar provider
        varchar external_id "порожнє"
        varchar status
        timestamptz created_at
        timestamptz paid_from "порожнє"
        timestamptz paid_until "порожнє"
    }
    company_modules {
        uuid id PK
        uuid company_id FK
        varchar module
        timestamptz enabled_at
        uuid enabled_by "порожнє"
    }
    company_edit_policies {
        uuid company_id PK
        int4 max_days
        int4 close_working_day
        int4 close_hour
    }
    company_detection_limits {
        uuid company_id PK,FK
        int4 daily_limit
    }
    system_settings {
        varchar key PK
        varchar value
        timestamptz updated_at
    }
    developer_grants {
        uuid id PK
        uuid company_id
        uuid created_by_user_id
        varchar code_id
        varchar code_hash
        int4 attempts
        jsonb permissions
        int4 duration_hours
        timestamptz created_at
        uuid developer_user_id "порожнє"
        timestamptz activated_at "порожнє"
        timestamptz expires_at "порожнє"
        timestamptz revoked_at "порожнє"
    }
    developer_audit {
        uuid id PK
        uuid company_id
        uuid grant_id
        uuid developer_user_id
        timestamptz at
        varchar method
        varchar path
        int4 status
    }
    developer_requests {
        uuid id PK
        uuid company_id FK
        uuid author_user_id
        varchar type
        varchar text
        uuid file_id FK "порожнє"
        varchar status
        timestamptz created_at
        timestamptz updated_at
    }
    import_batches {
        uuid id PK
        uuid company_id FK
        uuid user_id
        varchar type
        bpchar file_hash
        varchar mode
        int4 created
        int4 updated
        int4 skipped
        timestamptz created_at
    }
    languages {
        varchar code PK
        varchar name
    }
    translations {
        uuid id PK
        varchar language_code FK
        varchar key
        varchar value
        timestamptz updated_at
    }
```

## Інструменти

`models` визначає і тип, і бренд. Хто тримає інструмент, видно з відкритої видачі, окремого поля немає.

```mermaid
erDiagram
    brands ||--o{ models : "brand_id"
    tool_subtypes |o--o{ models : "tool_subtype_id"
    tool_types ||--o{ models : "tool_type_id"
    location_types ||--o{ locations : "location_type_id"
    models ||--o{ tools : "model_id"
    tool_statuses ||--o{ tools : "tool_status_id"
    files ||--o| tool_photos : "file_id"
    photo_types ||--o{ tool_photos : "photo_type_id"
    tools ||--o{ tool_photos : "tool_id"
    tools {
        uuid id PK
        uuid model_id FK
        varchar serial_number "порожнє"
        uuid tool_status_id FK
        timestamptz created_at
        numeric price
        uuid company_id FK
        varchar nickname "порожнє"
        bool nickname_in_gemini
        varchar nickname_note "порожнє"
    }
    models {
        uuid id PK
        varchar title
        uuid brand_id FK
        bool is_generic
        uuid tool_type_id FK
        uuid tool_subtype_id FK "порожнє"
        uuid company_id FK "порожнє"
    }
    brands {
        uuid id PK
        varchar title
        uuid company_id FK "порожнє"
    }
    tool_types {
        uuid id PK
        varchar title
        uuid company_id FK "порожнє"
    }
    tool_subtypes {
        uuid id PK
        varchar title
    }
    tool_statuses {
        uuid id PK
        varchar title
    }
    tool_photos {
        uuid id PK
        uuid tool_id FK
        timestamptz upload_date
        uuid photo_type_id FK
        uuid file_id FK
    }
    photo_types {
        uuid id PK
        varchar title
    }
    files {
        uuid id PK
        varchar storage_key
        varchar original_name
        varchar content_type
        int8 size_bytes
        timestamptz created_at
    }
    locations {
        uuid id PK
        varchar name
        uuid location_type_id FK
        varchar address "порожнє"
        float8 latitude
        float8 longitude
        bool is_active
        timestamptz created_at
        uuid company_id FK
    }
    location_types {
        uuid id PK
        varchar title
        uuid company_id FK "порожнє"
    }
```

## Видачі, передачі, борги

Видача посилається на розпізнане фото при отриманні та поверненні.

```mermaid
erDiagram
    files |o--o{ users : "photo_file_id"
    users |o--o{ tool_assignments : "cancelled_by_user_id"
    files |o--o{ tool_assignments : "damage_photo_file_id"
    detected_tools |o--o{ tool_assignments : "returned_detected_tool_id"
    locations |o--o{ tool_assignments : "returned_location_id"
    detected_tools ||--o{ tool_assignments : "taken_detected_tool_id"
    locations ||--o{ tool_assignments : "taken_location_id"
    tools ||--o{ tool_assignments : "tool_id"
    users ||--o{ tool_assignments : "user_id"
    users ||--o{ tool_transfers : "from_user_id"
    users ||--o{ tool_transfers : "to_user_id"
    tool_assignments ||--o{ tool_transfers : "tool_assignment_id"
    tool_assignments ||--o{ tool_liabilities : "tool_assignment_id"
    users ||--o{ tool_liabilities : "user_id"
    files ||--o| tool_liability_claims : "receipt_file_id"
    tool_liabilities ||--o{ tool_liability_claims : "tool_liability_id"
    tool_assignments {
        uuid id PK
        uuid taken_detected_tool_id FK
        uuid returned_detected_tool_id FK "порожнє"
        uuid tool_id FK
        uuid user_id FK
        uuid taken_location_id FK
        uuid returned_location_id FK "порожнє"
        timestamptz taken_at
        timestamptz returned_at "порожнє"
        timestamptz due_at "порожнє"
        timestamptz reminder_sent_at "порожнє"
        varchar damage_note "порожнє"
        uuid damage_photo_file_id FK "порожнє"
        bool is_damaged
        varchar cancel_reason "порожнє"
        timestamptz cancelled_at "порожнє"
        uuid cancelled_by_user_id FK "порожнє"
    }
    tool_transfers {
        uuid id PK
        uuid tool_assignment_id FK
        uuid from_user_id FK
        uuid to_user_id FK
        int4 status
        timestamptz initiated_at
        timestamptz responded_at "порожнє"
    }
    tool_liabilities {
        uuid id PK
        uuid tool_assignment_id FK
        uuid user_id FK
        numeric price_at_assignment
        timestamptz created_at
        timestamptz closed_at "порожнє"
        numeric compensation_amount "порожнє"
        varchar note "порожнє"
        int4 status
    }
    tool_liability_claims {
        uuid id PK
        uuid tool_liability_id FK
        uuid receipt_file_id FK
        varchar description
        int4 status
        timestamptz submitted_at
        timestamptz resolved_at "порожнє"
        varchar resolution_note "порожнє"
    }
    detected_tools {
        uuid id PK
        uuid photo_session_id FK
        uuid model_id FK "порожнє"
        varchar serial_number "порожнє"
        float4 confidence
        bool red_flagged
        varchar brand_text "порожнє"
        varchar model_text "порожнє"
        varchar type_text "порожнє"
    }
```

## Фото, розпізнавання, докази

`action_evidence` зберігає місце й час дії; `attention_flags` — позначки для адміністратора, зокрема
`self_approved`: адміністратор сам підтвердив свою заправку чи вирішив свій репорт. Борг за техніку зберігається в самому `damage_reports`.

```mermaid
erDiagram
    action_types ||--o{ photo_sessions : "action_type_id"
    files ||--o| photos_for_detection : "file_id"
    photo_sessions ||--o{ photos_for_detection : "photo_session_id"
    models |o--o{ detected_tools : "model_id"
    photo_sessions ||--o{ detected_tools : "photo_session_id"
    photo_sessions ||--o| detection_jobs : "photo_session_id"
    photo_sessions {
        uuid id PK
        float8 latitude
        float8 longitude
        uuid action_type_id FK
        timestamptz created_at
        uuid company_id FK
        timestamptz used_at "порожнє"
        uuid user_id "порожнє"
    }
    action_types {
        uuid id PK
        varchar title
    }
    photos_for_detection {
        uuid id PK
        uuid photo_session_id FK
        timestamptz upload_date
        uuid file_id FK
        varchar kind "порожнє"
    }
    detection_jobs {
        uuid id PK
        uuid company_id FK
        uuid user_id FK
        uuid photo_session_id FK
        varchar status
        int4 attempts
        timestamptz next_attempt_at
        timestamptz locked_until "порожнє"
        int4 contract_version
        jsonb result "порожнє"
        varchar error "порожнє"
        varchar images_hash "порожнє"
        timestamptz created_at
        timestamptz finished_at "порожнє"
        timestamptz result_seen_at "порожнє"
        bool is_verification
    }
    ai_calls {
        uuid id PK
        uuid company_id FK
        uuid subject_id
        timestamptz created_at
    }
    action_evidence {
        uuid id PK
        uuid company_id FK
        varchar subject_type
        uuid subject_id
        varchar action
        uuid user_id
        uuid photo_session_id "порожнє"
        timestamptz client_at "порожнє"
        timestamptz received_at
        float8 latitude "порожнє"
        float8 longitude "порожнє"
        float8 distance_meters "порожнє"
        numeric usage_value "порожнє"
        uuid chosen_model_id "порожнє"
        uuid detected_tool_id "порожнє"
        text chosen_nickname "порожнє"
    }
    attention_flags {
        uuid id PK
        uuid company_id FK
        varchar subject_type
        uuid subject_id
        varchar action
        varchar code
        varchar severity
        varchar details "порожнє"
        timestamptz created_at
        timestamptz reviewed_at "порожнє"
        uuid reviewed_by_user_id "порожнє"
        varchar review_comment "порожнє"
    }
```

## Пошкодження

```mermaid
erDiagram
    contours ||--o{ contour_choices : "contour_id"
    damage_reports ||--o{ photo_comparisons : "report_id"
    damage_reports {
        uuid id PK
        uuid company_id FK
        uuid tool_id "порожнє"
        uuid vehicle_id "порожнє"
        uuid assignment_id "порожнє"
        uuid responsible_user_id "порожнє"
        uuid reported_by_user_id
        varchar stage
        varchar type
        varchar severity
        varchar description
        varchar place "порожнє"
        numeric usage "порожнє"
        timestamptz occurred_at
        timestamptz reported_at
        uuid photo_session_id "порожнє"
        varchar status
        numeric repair_cost "порожнє"
        varchar payer "порожнє"
        numeric amount "порожнє"
        timestamptz paid_at "порожнє"
        timestamptz decided_at "порожнє"
        uuid decided_by_user_id "порожнє"
        varchar decision_note "порожнє"
        uuid maintenance_id "порожнє"
        uuid liability_id "порожнє"
        uuid invoice_file_id "порожнє"
    }
    photo_checks {
        uuid id PK
        uuid company_id FK
        varchar subject_type
        uuid subject_id
        varchar action
        uuid tool_id
        uuid user_id
        uuid photo_session_id
        uuid previous_session_id
        varchar status
        varchar wait_reason
        boolean mismatch
        boolean damaged
        jsonb findings
        varchar decision
    }
    photo_comparisons {
        uuid id PK
        uuid company_id FK
        uuid report_id FK
        uuid before_session_id
        uuid after_session_id
        uuid requested_by_user_id
        timestamptz created_at
        bool comparable
        jsonb findings
    }
    damage_acknowledgements {
        uuid id PK
        uuid company_id FK
        uuid report_id
        uuid user_id
        timestamptz at
    }
    contours {
        uuid id PK
        varchar kind
        varchar title
        varchar side
        varchar path
        timestamptz created_at
    }
    contour_choices {
        uuid id PK
        uuid company_id FK
        uuid vehicle_category_id "порожнє"
        uuid tool_type_id "порожнє"
        varchar side
        uuid contour_id FK
    }
    vehicle_photo_rules {
        uuid id PK
        uuid company_id FK
        uuid vehicle_category_id
        varchar sides
    }
    vehicle_categories {
        uuid id PK
        varchar title
        int4 usage_unit
        uuid company_id FK "порожнє"
    }
```

## Техніка

```mermaid
erDiagram
    vehicle_brands ||--o{ vehicle_models : "vehicle_brand_id"
    vehicle_categories ||--o{ vehicle_models : "vehicle_category_id"
    vehicle_models ||--o{ vehicles : "vehicle_model_id"
    vehicle_statuses ||--o{ vehicles : "vehicle_status_id"
    files |o--o{ vehicle_documents : "file_id"
    vehicle_document_types ||--o{ vehicle_documents : "vehicle_document_type_id"
    vehicles ||--o{ vehicle_documents : "vehicle_id"
    files ||--o| vehicle_photos : "file_id"
    vehicles ||--o{ vehicle_photos : "vehicle_id"
    vehicles {
        uuid id PK
        uuid company_id FK
        uuid vehicle_model_id FK
        uuid vehicle_status_id FK
        varchar plate_number "порожнє"
        varchar vin "порожнє"
        int4 year_made "порожнє"
        numeric price
        timestamptz created_at
    }
    vehicle_models {
        uuid id PK
        varchar title
        uuid vehicle_brand_id FK
        uuid vehicle_category_id FK
        bool is_generic
        uuid company_id FK "порожнє"
    }
    vehicle_brands {
        uuid id PK
        varchar title
        uuid company_id FK "порожнє"
    }
    vehicle_statuses {
        uuid id PK
        varchar title
    }
    vehicle_photos {
        uuid id PK
        uuid vehicle_id FK
        uuid photo_type_id FK
        uuid file_id FK
        timestamptz upload_date
    }
    vehicle_documents {
        uuid id PK
        uuid vehicle_id FK
        uuid vehicle_document_type_id FK
        varchar number "порожнє"
        timestamptz valid_from "порожнє"
        timestamptz valid_to "порожнє"
        uuid file_id FK "порожнє"
        timestamptz created_at
    }
    vehicle_document_types {
        uuid id PK
        varchar title
        uuid company_id FK "порожнє"
    }
```

## Операції з технікою

```mermaid
erDiagram
    files |o--o{ users : "photo_file_id"
    files ||--o| fuel_logs : "receipt_file_id"
    users ||--o{ fuel_logs : "user_id"
    vehicles ||--o{ fuel_logs : "vehicle_id"
    locations |o--o{ vehicle_assignments : "returned_location_id"
    locations ||--o{ vehicle_assignments : "taken_location_id"
    users ||--o{ vehicle_assignments : "user_id"
    vehicles ||--o{ vehicle_assignments : "vehicle_id"
    vehicles ||--o{ vehicle_couplings : "tractor_vehicle_id"
    vehicles ||--o{ vehicle_couplings : "trailer_vehicle_id"
    vehicles ||--o{ vehicle_maintenance : "vehicle_id"
    users ||--o{ vehicle_transfers : "from_user_id"
    users ||--o{ vehicle_transfers : "to_user_id"
    vehicle_assignments ||--o{ vehicle_transfers : "vehicle_assignment_id"
    vehicle_assignments {
        uuid id PK
        uuid vehicle_id FK
        uuid user_id FK
        uuid taken_location_id FK
        uuid returned_location_id FK "порожнє"
        timestamptz taken_at
        timestamptz returned_at "порожнє"
        timestamptz due_at "порожнє"
    }
    vehicle_transfers {
        uuid id PK
        uuid vehicle_assignment_id FK
        uuid from_user_id FK
        uuid to_user_id FK
        int4 status
        timestamptz initiated_at
        timestamptz responded_at "порожнє"
    }
    vehicle_couplings {
        uuid id PK
        uuid tractor_vehicle_id FK
        uuid trailer_vehicle_id FK
        timestamptz coupled_at
        timestamptz uncoupled_at "порожнє"
    }
    vehicle_maintenance {
        uuid id PK
        uuid vehicle_id FK
        int4 kind
        timestamptz performed_at
        int4 usage_at_event "порожнє"
        numeric cost
        varchar note "порожнє"
        timestamptz next_due_at "порожнє"
        int4 next_due_usage "порожнє"
        timestamptz created_at
        uuid created_by "порожнє"
    }
    fuel_logs {
        uuid id PK
        uuid vehicle_id FK
        uuid user_id FK
        int4 fuel_kind
        numeric liters
        numeric amount
        int4 usage_at_event "порожнє"
        uuid receipt_file_id FK
        int4 status
        varchar note "порожнє"
        timestamptz fueled_at
        timestamptz created_at
        uuid approved_by "порожнє"
        timestamptz approved_at "порожнє"
    }
```

## Робочий час і фотозвіти

```mermaid
erDiagram
    files |o--o{ users : "photo_file_id"
    locations ||--o{ work_shifts : "location_id"
    users ||--o{ work_shifts : "user_id"
    work_shifts ||--o{ work_breaks : "shift_id"
    users ||--o{ work_shift_edits : "edited_by"
    work_shifts ||--o{ work_shift_edits : "shift_id"
    locations ||--o{ work_reports : "location_id"
    users |o--o{ work_reports : "reviewed_by"
    work_shifts |o--o{ work_reports : "shift_id"
    users ||--o{ work_reports : "user_id"
    users ||--o{ work_report_comments : "author_id"
    work_reports ||--o{ work_report_comments : "report_id"
    files ||--o| work_report_photos : "file_id"
    work_reports ||--o{ work_report_photos : "report_id"
    work_reports ||--o{ work_report_tools : "report_id"
    tools ||--o{ work_report_tools : "tool_id"
    work_shifts {
        uuid id PK
        uuid user_id FK
        uuid location_id FK
        timestamptz started_at
        timestamptz ended_at "порожнє"
        float8 start_latitude "порожнє"
        float8 start_longitude "порожнє"
        float8 end_latitude "порожнє"
        float8 end_longitude "порожнє"
        varchar source
        varchar note "порожнє"
        timestamptz created_at
        timestamptz edited_at "порожнє"
    }
    work_breaks {
        uuid id PK
        uuid shift_id FK
        timestamptz started_at
        timestamptz ended_at "порожнє"
    }
    work_shift_edits {
        uuid id PK
        uuid shift_id FK
        uuid edited_by FK
        timestamptz edited_at
        timestamptz old_started_at
        timestamptz old_ended_at "порожнє"
        timestamptz new_started_at
        timestamptz new_ended_at "порожнє"
        varchar reason
        int4 new_worked_minutes "порожнє"
        int4 old_worked_minutes "порожнє"
    }
    work_reports {
        uuid id PK
        uuid user_id FK
        uuid location_id FK
        uuid shift_id FK "порожнє"
        timestamptz occurred_at
        varchar note
        float8 latitude "порожнє"
        float8 longitude "порожнє"
        varchar status
        uuid reviewed_by FK "порожнє"
        timestamptz reviewed_at "порожнє"
        timestamptz created_at
        timestamptz edited_at "порожнє"
    }
    work_report_photos {
        uuid id PK
        uuid report_id FK
        uuid file_id FK
        int4 position
        timestamptz removed_at "порожнє"
    }
    work_report_tools {
        uuid report_id PK,FK
        uuid tool_id PK,FK
    }
    work_report_comments {
        uuid id PK
        uuid report_id FK
        uuid author_id FK
        varchar text
        timestamptz created_at
    }
    work_report_edits {
        uuid id PK
        uuid report_id
        uuid edited_by
        timestamptz edited_at
        text old_note "порожнє"
        text new_note "порожнє"
        int4 photos_added
        int4 photos_removed
    }
```

## Оренда

```mermaid
erDiagram
    files |o--o{ users : "photo_file_id"
    users ||--o{ rentals : "created_by"
    renters ||--o{ rentals : "renter_id"
    files |o--o{ rental_items : "handed_over_photo_file_id"
    rentals ||--o{ rental_items : "rental_id"
    files |o--o{ rental_items : "returned_photo_file_id"
    tools ||--o{ rental_items : "tool_id"
    users ||--o{ rental_payments : "recorded_by"
    rentals ||--o{ rental_payments : "rental_id"
    renters {
        uuid id PK
        uuid company_id FK
        varchar name
        text phone "порожнє"
        text document_note "порожнє"
        timestamptz created_at
    }
    rentals {
        uuid id PK
        uuid company_id FK
        uuid renter_id FK
        uuid created_by FK
        timestamptz starts_at
        timestamptz due_at
        timestamptz closed_at "порожнє"
        numeric deposit
        varchar status
        varchar note "порожнє"
        timestamptz created_at
    }
    rental_items {
        uuid id PK
        uuid rental_id FK
        uuid tool_id FK
        numeric daily_price
        timestamptz handed_over_at "порожнє"
        uuid handed_over_photo_file_id FK "порожнє"
        timestamptz returned_at "порожнє"
        uuid returned_photo_file_id FK "порожнє"
        bool is_damaged
        varchar damage_note "порожнє"
    }
    rental_payments {
        uuid id PK
        uuid rental_id FK
        numeric amount
        varchar kind
        timestamptz paid_at
        uuid recorded_by FK
        varchar note "порожнє"
    }
```

## Синхронізація та черги

Ці таблиці навмисно майже не мають зовнішніх ключів: журнал переживає видалення запису.

```mermaid
erDiagram
    files |o--o{ users : "photo_file_id"
    files |o--o{ sync_actions : "file_id"
    users ||--o{ sync_actions : "user_id"
    users ||--o{ notification_outbox : "user_id"
    users ||--o{ detection_jobs : "user_id"
    sync_changes {
        int8 id PK
        uuid company_id "порожнє"
        varchar section
        uuid entity_id
        int8 transaction_id
        timestamptz changed_at
    }
    sync_horizon {
        int4 id PK
        int8 purged_through
    }
    sync_actions {
        uuid id PK
        uuid company_id FK
        uuid user_id FK
        varchar type
        timestamptz occurred_at
        timestamptz received_at
        varchar status
        varchar error "порожнє"
        varchar summary "порожнє"
        uuid result_id "порожнє"
        uuid file_id FK "порожнє"
        timestamptz resolved_at "порожнє"
    }
    notification_outbox {
        uuid id PK
        uuid user_id FK
        varchar kind
        varchar dedup_key
        uuid reference_id "порожнє"
        varchar title
        varchar body
        varchar route
        varchar status
        int4 attempts
        timestamptz next_attempt_at
        timestamptz created_at
        timestamptz sent_at "порожнє"
        varchar last_error "порожнє"
    }
```
