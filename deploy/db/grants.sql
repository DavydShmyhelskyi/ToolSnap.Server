-- Права сервісів на таблиці. Запускається після того, як API застосував міграції
-- (сервіс db-grants у docker-compose.yml), і повторно після кожного оновлення — команди
-- ідемпотентні. Нова таблиця, потрібна сервісу, додається сюди явно.

-- Перевірка «схема не застаріла» (/health/ready).
GRANT SELECT ON "__EFMigrationsHistory" TO toolsnap_notifications, toolsnap_detection;

-- Сервіс сповіщень: лише черга, адресат і його пристрої.
GRANT SELECT, UPDATE ON notification_outbox TO toolsnap_notifications;
GRANT SELECT ON users, roles, files, user_sessions TO toolsnap_notifications;
GRANT SELECT, DELETE ON user_devices TO toolsnap_notifications;
