# Сервер ToolSnap

ToolSnap допомагає будівельній чи сервісній компанії знати, де її інструмент і техніка, хто за них відповідає і в
якому вони стані. Працівник фотографує інструмент телефоном, коли бере його й коли повертає, а адміністрація бачить
усе в панелі: видачі, прострочення, пошкодження, борги, пальне, документи.

**▶ [Спробуйте самі](https://davydshmyhelskyi.github.io/ToolSnap.Demo/)**: панель і застосунок просто в браузері, з вигаданими даними.

Цей сайт — про **сервер**: програму, яка зберігає дані, перевіряє права, розсилає сповіщення і звертається до ШІ.

## З чого складається система

```mermaid
flowchart LR
  app["Застосунок на телефоні<br/>працівники й адміністрація"] -- "дії, фото" --> api
  panel["Панель у браузері<br/>власник і адміністратор"] -- "запити" --> api
  api["Сервер<br/>(цей сайт)"] --> db[("База<br/>PostgreSQL")]
  api --> files[("Фото<br/>й чеки")]
  api --> gemini["Google Gemini<br/>розпізнавання фото"]
  api --> fcm["Firebase<br/>push-сповіщення"]
```

| Частина | Для кого | Документація | Код |
|---|---|---|---|
| **Сервер** | той, хто встановлює й обслуговує | ви тут | [ToolSnap.Server](https://github.com/DavydShmyhelskyi/ToolSnap.Server) |
| **Панель** | власник компанії, адміністратор | [Панель адміністратора](https://davydshmyhelskyi.github.io/ToolSnap.AdminReact/) | [ToolSnap.AdminReact](https://github.com/DavydShmyhelskyi/ToolSnap.AdminReact) |
| **Застосунок** | працівники, також адміністрація | [Мобільний застосунок](https://davydshmyhelskyi.github.io/ToolSnap.Flutter/) | [ToolSnap.Flutter](https://github.com/DavydShmyhelskyi/ToolSnap.Flutter) |

## З чого почати

- **Хочу подивитися, що вона вміє** → [Можливості](features.md) і [Ролі й права](roles.md).
- **Хочу запустити в себе** → [Встановлення й запуск](install.md), потім [Налаштування](settings.md) і
  [Сервер в інтернеті](hosting.md).
- **Уже працює, треба обслуговувати** → [Резервні копії](backup.md), [Оновлення й відкат](update.md),
  [Часті проблеми](troubleshooting.md).
- **Хочу зрозуміти, як зроблено** → [Архітектура](architecture.md), [База даних](database.md), [API](api.md),
  [Безпека](security.md).

## Як це виглядає

Компанія й люди на знімках вигадані.

![Панель: огляд компанії](assets/img/panel-overview.webp)

<div class="phones" markdown>
<figure markdown>
![Застосунок: головний екран](assets/img/app-home.webp)
<figcaption>Головний екран застосунку</figcaption>
</figure>
<figure markdown>
![Застосунок: підтвердження розпізнаного](assets/img/app-confirm.webp)
<figcaption>Підтвердження після розпізнавання</figcaption>
</figure>
<figure markdown>
![Застосунок: де інструмент](assets/img/app-where.webp)
<figcaption>Де інструмент і хто його тримає</figcaption>
</figure>
</div>

## Наскільки цьому можна вірити

Описи звірено з кодом версії 1.0.0. Що перевірено на ділі, а що ні (наприклад, справжній телефон чи iOS), чесно
перелічено на сторінці [Що перевірено](verified.md).
