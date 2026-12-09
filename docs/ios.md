# iOS: що потрібно, щоб випустити застосунок

Зараз застосунок збирається лише під Android: Mac немає, збірки для iOS не робилися.
Нижче перелік того, що треба зробити пізніше.

## Що потрібно мати
1. **Акаунт Apple Developer** (платний, щорічний). Без нього не можна ні встановити
   застосунок на телефон поза розробкою, ні опублікувати в App Store / TestFlight.
2. **Збірка на macOS.** Варіанти: власний Mac із Xcode або хмарна збірка
   (**Codemagic**, GitHub Actions `macos-latest`). Для хмарної збірки потрібні
   сертифікат розповсюдження й provisioning profile (їх можна створити в акаунті Apple).
3. **APNs** для push: ключ APNs (`.p8`) створюється в акаунті Apple й завантажується
   у Firebase (Project settings → Cloud Messaging → Apple app configuration). Серверна
   частина не змінюється: Firebase сам доставляє на iOS за FCM-ідентифікатором.

## Зміни в проєкті
- `ios/Runner`: bundle identifier (як в Android: `com.grafdavid.toolsnap`), версії, Team.
- Додати `GoogleService-Info.plist` з Firebase (у git не комітимо, як і `google-services.json`).
- Увімкнути можливості Push Notifications і Background Modes (Remote notifications).
- Дозволи в `Info.plist`: камера, галерея, геолокація, Face ID (біометрія), з поясненнями
  українською (`NSCameraUsageDescription`, `NSPhotoLibraryUsageDescription`,
  `NSLocationWhenInUseUsageDescription`, `NSFaceIDUsageDescription`).
- Перевірити пакети з нативною частиною: `sqlite3` (шифрована база `sqlite3mc`),
  `flutter_secure_storage`, `local_auth`, `image_picker`, `geolocator`, `connectivity_plus`.
- Основну піктограму згенерувати для iOS (вже передбачено в `flutter_launcher_icons`:
  `ios: true`, окремий темний варіант `icon_ios_dark.png`).

## Вибір піктограми застосунку на iOS
На iOS альтернативні піктограми задаються інакше, ніж на Android:
1. Додати набори піктограм (`.appiconset`) для кожного варіанта в `ios/Runner/Assets.xcassets`
   і вказати їх у **Build Settings → Alternate App Icon Sets** (або в `Info.plist`,
   ключ `CFBundleIcons` → `CFBundleAlternateIcons`).
2. Перемикати з коду викликом `UIApplication.shared.setAlternateIconName(...)` через
   `MethodChannel` (на iOS система сама показує користувачеві повідомлення про зміну
   піктограми; закривати застосунок не треба).
3. У Flutter-коді вже є інтерфейс сервісу вибору піктограми (`AppIconService`): достатньо
   додати реалізацію для iOS, UI не змінюється.

## Орієнтовна послідовність
Акаунт Apple Developer → Firebase (iOS app + APNs-ключ) → налаштування проєкту → збірка в
Codemagic → TestFlight → перевірка push, камери, біометрії, офлайн-черги → App Store.
