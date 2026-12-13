# Листи (зміна пошти)

Сервер надсилає листи лише в одному випадку: людина змінює власну пошту в профілі.
На нову адресу приходить одноразове посилання (діє 60 хвилин), на стару — повідомлення
про запит. Доки посилання не підтверджено кнопкою на сторінці, діє стара пошта.

## Два постачальники

| `Email:Provider` | Що робить | Коли |
|---|---|---|
| `log` (типово) | лист пишеться в журнал API і файлом у теку `mail-outbox/` | розробка: назовні нічого не йде |
| `smtp` | лист надсилається через SMTP зі STARTTLS | справжні листи |

З `log` посилання з листа потрапляє в журнал, тому на справжньому сервері вмикайте `smtp`.

## Справжні листи через Gmail

1. Створіть **окрему** скриньку Gmail для сповіщень (не особисту).
2. У цій скриньці: «Обліковий запис Google» → «Безпека» → увімкніть **двоетапну перевірку**.
3. Там само відкрийте «Паролі застосунків» (або https://myaccount.google.com/apppasswords),
   введіть назву, наприклад `ToolSnap`, і скопіюйте пароль із 16 символів. Google показує
   його один раз.
4. Додайте значення в User Secrets проєкту API (не в `appsettings.json` і не в репозиторій).
   Виконуйте в теці сервера:

```powershell
dotnet user-secrets set "Email:Provider" "smtp" --project src/Api
dotnet user-secrets set "Email:User" "<адреса скриньки>" --project src/Api
dotnet user-secrets set "Email:Password" "<пароль застосунку>" --project src/Api
dotnet user-secrets set "Email:PublicBaseUrl" "<адреса API, яку бачить отримувач листа>" --project src/Api
```

Хост і порт Gmail уже типові (`Email:Host` = `smtp.gmail.com`, `Email:Port` = `587`).
`Email:PublicBaseUrl` — це адреса, за якою людина зі свого пристрою відкриє API
(наприклад `https://toolsnap.example.com`). Без неї з `smtp` листи з посиланнями не
надсилаються. Для перевірки на своєму комп'ютері: `http://127.0.0.1:5029`.

5. Перезапустіть API, у профілі панелі змініть пошту й перевірте обидві скриньки.

У Docker ті самі значення задаються у файлі `.env` (поза git): `EMAIL_PROVIDER`,
`EMAIL_USER`, `EMAIL_PASSWORD`, `EMAIL_PUBLIC_BASE_URL`.

## Локальна тестова скринька з веб-переглядом (за бажанням)

Замість `log` можна підняти SMTP-приймач Mailpit: листи видно на http://127.0.0.1:8025 і
назовні вони не йдуть.

```powershell
docker run -d --name toolsnap-mail -p 127.0.0.1:1025:1025 -p 127.0.0.1:8025:8025 axllent/mailpit
```

Налаштування: `Email:Provider=smtp`, `Email:Host=127.0.0.1`, `Email:Port=1025`,
`Email:EnableSsl=false`, `Email:From=toolsnap@localhost`,
`Email:PublicBaseUrl=http://127.0.0.1:5029`.

## Інші налаштування

| Ключ | Типово | Що означає |
|---|---|---|
| `Email:ChangeLinkMinutes` | 60 | скільки діє посилання |
| `Email:ChangeRequestsPerHour` | 3 | запитів і повторних надсилань на людину за годину |
| `Email:OutboxDirectory` | `mail-outbox` | тека листів постачальника `log` |
| `Email:From` | `Email:User` | адреса відправника |

## API

| Маршрут | Хто | Що |
|---|---|---|
| `GET users/{id}/email-change` | сам | адреса, що чекає підтвердження, і строк |
| `POST users/{id}/email-change` | сам | `{ newEmail, currentPassword }` |
| `POST users/{id}/email-change/resend` | сам | нове посилання на ту саму адресу |
| `DELETE users/{id}/email-change` | сам | скасувати |
| `GET`/`POST email-change/confirm` | за посиланням | сторінка з кнопкою та саме підтвердження |

Через `PUT users/{id}` власну пошту змінити не можна. Власник чи адміністратор, як і
раніше, змінює пошту іншого працівника одразу.

Посилання перестає діяти після підтвердження, скасування, нового запиту, зміни пароля чи
пошти та деактивації. У базі лежить лише хеш токена, нова адреса зашифрована.
