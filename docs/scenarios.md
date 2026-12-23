# Головні сценарії

## Узяти інструмент за фото

```mermaid
sequenceDiagram
    actor W as Працівник
    participant A as Застосунок
    participant S as API
    participant Q as База, черга detection_jobs
    participant D as Розпізнавання
    participant G as Gemini
    W->>A: фотографує інструмент
    A->>S: POST /photo-sessions, POST /photos-for-detection
    A->>S: POST /photos-for-detection/detect/{сесія}?wait=5
    S->>Q: завдання в межах денного ліміту
    D->>Q: бере завдання (SKIP LOCKED)
    D->>G: фото й перелік моделей компанії
    G-->>D: тип, бренд, модель, впевненість
    D->>Q: результат
    S-->>A: результат або 202 і номер завдання
    W->>A: підтверджує або обирає вручну
    A->>S: POST /sync, дія tool.take
    S-->>A: applied або причина відмови
```

Без мережі розпізнавання немає: фото лишається при дії, інструмент обирають вручну або сканують QR-наліпку.

## Робота без зв'язку

```mermaid
sequenceDiagram
    participant A as Застосунок
    participant S as API
    participant B as База
    A->>A: дія в локальну чергу: UUID, час, фото, попередня дія
    Note over A: мережа з'явилася
    A->>S: POST /sync {позначка, дії}
    loop кожна дія окремо
        S->>B: цей UUID уже оброблено?
        alt так
            B-->>S: збережений підсумок
        else ні
            S->>B: транзакція: перевірка, зміна, запис UUID
        end
    end
    S->>B: що змінилося після позначки
    S-->>A: підсумки, зміни, видалене, нова позначка
    A->>A: applied і rejected зникають з черги, retry лишається
```

Погана дія відхиляється сама й не зупиняє решту пакета. Докладно — [offline.md](offline.md).

## Повернення й борг за пошкодження

```mermaid
stateDiagram-v2
    [*] --> Видано: взяти з фото
    Видано --> Видано: передача прийнята, інший власник
    Видано --> Повернено: повернути з фото
    Видано --> Репорт: повідомити про пошкодження
    Повернено --> Репорт: повернуто з пошкодженням
    Репорт --> Ремонт: рішення адміністратора
    Репорт --> Закрито: платить компанія або репорт відхилено
    Репорт --> Борг: платить працівник
    Ремонт --> Борг: платить працівник
    Борг --> Перевірка: працівник додав квитанцію
    Перевірка --> Борг: квитанцію відхилено
    Перевірка --> Закрито: компенсовано
    Борг --> Закрито: списано
    Закрито --> [*]
```

## Передача між працівниками

```mermaid
sequenceDiagram
    actor A as Відправник
    participant S as API
    participant N as Сповіщення
    actor B as Отримувач
    A->>S: tool.transfer
    S->>N: push у чергу в тій самій транзакції
    N-->>B: «Вам передають інструмент»
    alt приймає
        B->>S: transfer.accept з фото
        S-->>B: інструмент за отримувачем
        S->>N: «Передачу прийнято»
        N-->>A: push
    else відхиляє
        B->>S: transfer.reject
        S->>N: «Передачу відхилено»
        N-->>A: push
    end
```

Якщо відправник тим часом повертає інструмент, виконується перша дія, а друга отримує відмову.

## Вхід у панель за кодом із телефона

```mermaid
sequenceDiagram
    participant P as Панель
    participant S as API
    participant A as Застосунок
    P->>S: POST /auth/admin-login/request
    S-->>P: код із 6 цифр і довгий секрет
    Note over P: код на екрані, секрет лише в пам'яті
    A->>S: POST /auth/admin-login/lookup {код}
    S-->>A: браузер і час запиту
    A->>S: POST /auth/admin-login/{id}/approve
    loop доки не підтверджено, до 2 хвилин
        P->>S: POST /auth/admin-login/complete {секрет}
    end
    S-->>P: сесія панелі, refresh у httpOnly cookie
```
