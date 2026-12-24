# Резервні копії

Щоб відновити систему, потрібні **три** речі. Без будь-якої з них копія неповна.

| Що | Де лежить |
|---|---|
| База | контейнер PostgreSQL |
| Фото й чеки | том `uploads` (Docker) або тека `uploads` поруч із сервером |
| Ключі шифрування | `.env` або User Secrets |

!!! tip "Сервер в інтернеті"
    Там копії робить і перевіряє служба `backup`, щоночі й сама: [Сервер в інтернеті → Копії](hosting.md#5-копії). Команди нижче — для
    запуску без неї.

## Docker Compose

Виконуйте в теці сервера. Копії складаються на рівень вище, щоб не потрапити в git.

1. Зупиніть записи, щоб база й фото збігалися:

    ```bash
    docker compose stop api notifications detection
    ```

2. Скопіюйте базу:

    ```bash
    docker compose exec -T db sh -c 'pg_dump -U "$POSTGRES_USER" -Fc "$POSTGRES_DB"' > ../toolsnap.dump
    ```

3. Скопіюйте фото:

    ```bash
    docker run --rm -v toolsnap_uploads:/from:ro -v "$PWD/..":/to postgres:16 tar czf /to/uploads.tgz -C /from .
    ```

    У Git Bash для Windows шляхи пишуться інакше:

    ```bash
    MSYS_NO_PATHCONV=1 docker run --rm -v toolsnap_uploads:/from:ro -v "$(pwd -W)/..":/to postgres:16 tar czf /to/uploads.tgz -C /from .
    ```

4. Перевірте, що копія бази читається. Має вивести число, більше за 70:

    ```bash
    docker compose exec -T db pg_restore --list < ../toolsnap.dump | grep -c "TABLE DATA"
    ```

5. Запустіть знову: `docker compose start api notifications detection`.

!!! warning "Windows: не через PowerShell"
    `>` у Windows PowerShell 5.1 перетворює двійковий файл на текст і псує копію. Виконуйте ці команди в Git Bash або
    копіюйте через контейнер, як нижче.

## Локальна база (`toolsnap-db`)

Ці команди безпечні для PowerShell:

```powershell
docker exec toolsnap-db pg_dump -U postgres -Fc -f /tmp/b.dump toolsnap-db
docker cp toolsnap-db:/tmp/b.dump .\toolsnap.dump
docker exec toolsnap-db pg_restore --list /tmp/b.dump
```

Фото — тека `src/Api/uploads`; скопіюйте її звичайним способом.

## Відновлення

Відновлюйте **в нову базу**, а не поверх старої: стара лишиться недоторканою, і можна буде повернутися.

=== "Docker Compose"

    ```bash
    docker compose stop api notifications detection
    docker compose exec -T db sh -c 'createdb -U "$POSTGRES_USER" -O toolsnap_api toolsnap_restored'
    docker compose exec -T db sh -c 'pg_restore -U "$POSTGRES_USER" -d toolsnap_restored' < ../toolsnap.dump
    ```

    Далі в `.env` задайте `POSTGRES_DB=toolsnap_restored` і запустіть: `docker compose up -d --no-build`.

=== "Локальна база"

    ```powershell
    docker exec toolsnap-db createdb -U postgres toolsnap-restored
    docker cp .\toolsnap.dump toolsnap-db:/tmp/b.dump
    docker exec toolsnap-db pg_restore -U postgres -d toolsnap-restored --no-owner /tmp/b.dump
    ```

    Далі вкажіть `toolsnap-restored` у рядку підключення.

Перевірте `/health/ready`, вхід, одну видачу й одне повернення.

## Поради

- Робіть копію **щодня** і **перед кожним оновленням**.
- Тримайте хоча б одну копію не на тому самому комп'ютері й зашифруйте її: у ній дані людей.
- Раз на кілька місяців пробуйте відновити. Копія, яку ніхто не перевіряв, — це лише надія.
- Без служби `backup` розкладу копій немає: налаштуйте його засобами комп'ютера (cron, Планувальник завдань).
