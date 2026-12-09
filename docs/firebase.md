# Push-сповіщення (Firebase Cloud Messaging)

Код готовий; без ваших ключів сповіщення просто чекають у черзі (`notification_outbox`),
нічого не губиться. Що потрібно створити самому:

## 1. Проєкт Firebase і Android-застосунок

1. https://console.firebase.google.com → **Add project** (назва довільна, Analytics не потрібна).
2. У проєкті: **Add app → Android**, назва пакета **`com.grafdavid.toolsnap`**.
3. Завантажте **`google-services.json`** і покладіть сюди:

   ```
   ToolSnap.Flutter/android/app/google-services.json
   ```

   Файл уже в `.gitignore`. Поки його немає, збірка працює як раніше, а push вимкнений.
4. Перезберіть і встановіть застосунок (`flutter build apk --debug ...`). Дозвіл на
   сповіщення застосунок попросить після входу.

## 2. Ключ сервера

1. Firebase → **Project settings → Service accounts → Generate new private key**.
2. Збережіть файл **поза репозиторієм**, наприклад `C:\secrets\toolsnap-firebase.json`.
3. Вкажіть шлях у User Secrets API:

   ```powershell
   dotnet user-secrets set "Firebase:ServiceAccountPath" "C:\secrets\toolsnap-firebase.json" --project src/Api
   ```

   На хостингу — змінна середовища `Firebase__ServiceAccountPath` (або стандартна
   `GOOGLE_APPLICATION_CREDENTIALS`). Ключ не кладіть у git і не надсилайте нікому: з ним
   можна слати сповіщення від імені проєкту.
4. Перезапустіть API. У журналі з'явиться «Firebase Cloud Messaging підключено».

## Як це працює

- Застосунок (firebase_messaging 17) віддає **Firebase Installation ID (FID)**, а не старий
  реєстраційний токен. Сервер (FirebaseAdmin 3.7.1) надсилає на нього через поле `fid`.
- FID зберігається в `users.fcm_token` зашифрованим. Якщо при реєстрації не було мережі,
  застосунок донесе його після найближчої синхронізації.
- Сповіщення ставляться в `notification_outbox` з унікальним ключем (`deadline:<видача>`),
  тож після перезапуску сервера дублікатів не буде. Розсилка кожні 30 секунд:
  - помилка зв'язку чи ліміти — повтор через 1, 2, 4, 8, 16 хвилин, потім відмова;
  - `Unregistered`/`InvalidArgument`/`SenderIdMismatch` — FID видаляється з користувача;
  - немає ключа Firebase чи FID — сповіщення чекає (до доби) і піде, щойно він з'явиться;
  - нагадування про термін позначається надісланим лише після доставки.
- Push несе `route` і `sync=1`: застосунок відкриває екран і синхронізується.

## Обмеження

- Один пристрій на користувача (`users.fcm_token`): другий пристрій витіснить перший.
- iOS не налаштовано (потрібні APNs-ключ і `GoogleService-Info.plist`).
