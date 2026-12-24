# Архітектурні рішення (ADR)

Один файл — одне рішення: `NNNN-коротка-назва.md`. Номери не змінюються й не використовуються вдруге. Прийняте рішення
не переписують: нове отримує свій номер, а старе — статус «Superseded by NNNN».

Статуси: **Proposed**, **Accepted**, **Superseded**.

| № | Рішення | Статус |
|---|---|---|
| [0001](0001-two-background-services.md) | Модульний моноліт і два фонові сервіси | Accepted |
| [0002](0002-postgresql-queue.md) | Черги в PostgreSQL замість брокера | Accepted |
| [0003](0003-single-host-compose.md) | Одна машина з docker compose і спільний том фото | Accepted |
| [0004](0004-server-thumbnails.md) | Мініатюри робить API за першим запитом | Accepted |

Нове рішення: скопіюйте [шаблон](../templates/adr.md).
