-- Права сервісів на таблиці. Запускається після того, як API застосував міграції
-- (сервіс db-grants у docker-compose.yml), і повторно після кожного оновлення — команди
-- ідемпотентні. Нова таблиця, потрібна сервісу, додається сюди явно.

-- Перевірка «схема не застаріла» (/health/ready).
GRANT SELECT ON "__EFMigrationsHistory" TO toolsnap_notifications, toolsnap_detection;

-- Сервіс сповіщень: лише черга, адресат і його пристрої.
GRANT SELECT, UPDATE ON notification_outbox TO toolsnap_notifications;
GRANT SELECT ON users, roles, files, user_sessions TO toolsnap_notifications;
GRANT SELECT, DELETE ON user_devices TO toolsnap_notifications;

-- Сервіс розпізнавання: черга завдань, фото сесії, каталог для промпта, push «результат готовий».
GRANT SELECT, UPDATE ON detection_jobs TO toolsnap_detection;
GRANT SELECT ON photo_sessions, photos_for_detection, files TO toolsnap_detection;
GRANT SELECT ON brands, models, tool_types, tools TO toolsnap_detection;
GRANT SELECT, INSERT ON notification_outbox TO toolsnap_detection;
-- Мова push: лише мова людини та її компанії, без персональних даних.
GRANT SELECT (id, company_id, language_code) ON users TO toolsnap_detection;
GRANT SELECT (id, language_code) ON companies TO toolsnap_detection;

-- Сервіс сповіщень перед push «результат готовий» перевіряє, чи результат уже забрано.
GRANT SELECT ON detection_jobs TO toolsnap_notifications;
-- А перед нагадуванням про термін — чи видачу ще не повернули й не скасували.
GRANT SELECT ON tool_assignments TO toolsnap_notifications;
-- А перед push «вам передають» — чи передача ще чекає відповіді.
GRANT SELECT ON tool_transfers, vehicle_transfers, vehicle_assignments TO toolsnap_notifications;
