# Сервер в інтернеті

Покрокова інструкція: від порожнього сервера до робочої системи з HTTPS і щоденними копіями. Розрахована на одну машину
з Linux; команди — для Ubuntu 24.04.

```mermaid
flowchart LR
  phone["Телефони"] -- HTTPS --> proxy
  browser["Панель у браузері"] -- HTTPS --> proxy
  subgraph server["Ваш сервер"]
    proxy["proxy (Caddy)<br/>порти 80 і 443"] --> api
    api --> db[("db")]
    api --> photos[("фото")]
    notifications --> db
    detection --> db
    backup["backup<br/>щоночі"] --> copies[["тека копій"]]
  end
  copies -. "ви забираєте" .-> away["інший комп'ютер"]
```

Назовні відкрито лише `proxy`. До бази й API напряму з інтернету не достукатися.

## Що підготувати

| Що | Навіщо |
|---|---|
| Сервер (VPS): 2 ядра, 4 ГБ пам'яті, 40 ГБ диска | уся система на ньому; у спокої вона займає близько 400 МБ пам'яті, решта — запас |
| Домен, наприклад `toolsnap.example.com` | без нього немає HTTPS, а без HTTPS браузер не збереже вхід |
| Запис `A` домену на адресу сервера | за ним Let's Encrypt перевіряє, що домен ваш |
| Менеджер паролів | для ключів шифрування |

Розміри взято із запасом: навантаження на справжньому сервері ще [не заміряно](verified.md).

## 1. Сервер

Зайдіть на сервер через SSH і виконайте:

```bash
sudo apt update && sudo apt upgrade -y
curl -fsSL https://get.docker.com | sudo sh
sudo usermod -aG docker $USER     # діє після повторного входу
sudo ufw allow OpenSSH && sudo ufw allow 80,443/tcp && sudo ufw enable
```

!!! warning "Файрвол не закриває порти Docker"
    Порти, опубліковані контейнером, обходять `ufw`. Тому в цій збірці їх публікує лише `proxy`. Не додавайте `ports:`
    іншим службам.

У панелі хостингу ввімкніть шифрування диска, якщо воно є: імена, координати й фото окремо не шифруються
([Безпека](security.md#хостинг)).

## 2. Код і панель

```bash
git clone https://github.com/DavydShmyhelskyi/ToolSnap.Server.git toolsnap
cd toolsnap
git switch --detach v<версія>
```

Потрібна версія, новіша за 1.0.0. Якщо такої ще немає, останню команду пропустіть, а в кроці 4 додайте `--build`.

Панель — це готові файли. Візьміть архів зі [сторінки релізів](https://github.com/DavydShmyhelskyi/ToolSnap.AdminReact/releases)
і розпакуйте в теку `panel`:

```bash
sudo apt install -y unzip
curl -fLO https://github.com/DavydShmyhelskyi/ToolSnap.AdminReact/releases/download/v<версія>/toolsnap-admin-<версія>.zip
unzip toolsnap-admin-<версія>.zip -d panel
```

## 3. Налаштування

Створіть `.env` і заповніть його, як у [Встановленні](install.md#docker-compose), кроки 2 і 3. Потім приберіть `#` перед
рядками для сервера в інтернеті та впишіть свій домен:

```ini
COMPOSE_FILE=docker-compose.yml:docker-compose.hosting.yml
TOOLSNAP_DOMAIN=toolsnap.example.com
```

Перший рядок підключає HTTPS і копії. Далі всі команди `docker compose` пишуться як завжди.

| Рядок | Типово | Що означає |
|---|---|---|
| `PANEL_DIR` | `./panel` | тека з файлами панелі |
| `BACKUP_DIR` | `../toolsnap-backups` | куди складати копії |
| `BACKUP_TIME` | `02:30` | коли робити копію, за Києвом |
| `BACKUP_KEEP_DAYS` | `14` | скільки днів тримати знімки бази |

```bash
chmod 600 .env
```

!!! danger "Збережіть ключі зараз"
    `ENCRYPTION_KEY` і `ENCRYPTION_LOOKUP_KEY` скопіюйте в менеджер паролів. Копія бази без них марна: ніхто не увійде.
    Не кладіть їх поруч із копіями: хто має обидва, той читає все.

## 4. Запуск

```bash
docker compose up -d
docker compose ps
```

За хвилину `api`, `db`, `proxy` і `backup` мають працювати. `notifications` і `detection` будуть «unhealthy», поки не задано
ключі Firebase і Gemini. Перевірте:

```bash
curl https://toolsnap.example.com/api/health/ready     # Healthy
docker compose logs backup                             # Копія … готова й перевірена
```

- **Панель:** `https://toolsnap.example.com`.
- **Застосунок** збирають з адресою `https://toolsnap.example.com/api`
  ([як](https://davydshmyhelskyi.github.io/ToolSnap.Flutter/install/)).

Сертифікат не з'явився? Подивіться `docker compose logs proxy`. Найчастіше запис `A` ще не розійшовся або порт 80 закрито в
панелі хостингу.

## 5. Копії

Щоночі служба `backup`:

1. копіює базу в `db/<дата>.dump`, а нові фото — в `uploads`;
2. **відновлює копію в тимчасову базу** й перевіряє, що там є компанії та що всі фото на місці;
3. лише тоді вважає копію вдалою, а знімки бази, старші за `BACKUP_KEEP_DAYS`, прибирає.

Невдалу копію вона повторює за годину. Якщо свіжої немає понад 26 годин, `docker compose ps` показує `backup` як «unhealthy».
Копія просто зараз: `docker compose exec backup bash /scripts/backup.sh`.

!!! warning "Копія на тому самому сервері — ще не копія"
    Якщо сервер зникне, зникне й вона. Забирайте теку на інший комп'ютер із зашифрованим диском: у ній дані людей.
    Наприклад, раз на день зі свого комп'ютера (власник теки — `root`, тому вхід теж від нього):

    ```bash
    rsync -a root@toolsnap.example.com:/шлях/до/toolsnap-backups/ ./toolsnap-backups/
    ```

Фото, видалене в системі, у копії лишається: це захист від помилкового видалення. Якщо людина просить прибрати її дані, приберіть
їх і з копії.

## 6. Відновлення

Відновлення **не змінює** наявну базу: воно створює нову, а до фото лише додає ті, яких бракує.

=== "На тому самому сервері"

    ```bash
    docker compose run --rm restore              # покаже список копій
    docker compose run --rm restore 2026-12-25_023000
    ```

    Команда назве нову базу. Впишіть її в `.env` (`POSTGRES_DB=toolsnap_2026_12_25_023000`) і виконайте
    `docker compose up -d`.

=== "На новому сервері"

    Пройдіть кроки 1–3. Ключі шифрування візьміть **старі**, паролі бази можна нові. Покладіть теку копій у `BACKUP_DIR`,
    далі:

    ```bash
    docker compose up -d db
    docker compose run --rm restore 2026-12-25_023000
    ```

    Впишіть назву нової бази в `.env` і виконайте `docker compose up -d`. Поміняйте запис `A` домену на нову адресу.

Після відновлення перевірте вхід, пошту одного працівника й одне фото. Телефони не надішлють удруге дії, які вже прийняв старий
сервер: [звірте видачі](update.md#відкат) за час після копії.

Раз на кілька місяців проходьте другу вкладку на запасній машині. Щоденна перевірка доводить, що копія ціла, але не що ви маєте
правильні ключі.

## 7. Далі

- **Стеження.** Підключіть будь-яку службу перевірки сайтів до `https://ваш-домен/api/health/ready`.
- **Оновлення** — [за інструкцією](update.md); панель: замініть вміст теки `panel`.
- **Журнали** обмежено: до 100 МБ на службу, старе видаляється само.
- **Не вистачає однієї машини?** Чому зараз саме так і що міняти —
  [ADR 0003](https://github.com/DavydShmyhelskyi/ToolSnap.Server/blob/master/docs/adr/0003-single-host-compose.md).
