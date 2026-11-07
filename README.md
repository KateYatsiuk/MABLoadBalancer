# MAB Load Balancer

Балансувальник навантаження, який використовує алгоритми **Multi-Armed Bandit (MAB)** для адаптивної маршрутизації запитів до найефективніших бекенд-воркерів - навчається в реальному часі, визначає які з них найшвидші та найнадійніші.

## Огляд

Традиційні балансувальники навантаження (Round Robin, Least Connections) рівномірно розподіляють запити між усіма бекендами незалежно від їхньої реальної продуктивності. Цей проєкт застосовує методи навчання, щоб автоматично виявляти та надавати перевагу кращим воркерам на основі спостережуваної затримки та рівня успішності.

Три MAB-алгоритми надаються разом із базовим Round-Robin для порівняння:

| Ключ стратегії      | Алгоритм                | Опис                                                      |
| ------------------- | ----------------------- | --------------------------------------------------------- |
| `round-robin`       | Round Robin             | Базовий - циклічно перебирає воркерів по черзі            |
| `epsilon-greedy-01` | Epsilon-Greedy (ε=0.10) | Досліджує 10% часу, решту - використовує найкращий воркер |
| `epsilon-greedy-02` | Epsilon-Greedy (ε=0.20) | Агресивніше дослідження (20%)                             |
| `ucb`               | UCB1 (c=1.41)           | Дослідження на основі довірчих інтервалів                 |
| `thompson`          | Thompson Sampling       | Байєсівський підхід з бета-розподілами                    |

## Архітектура

```
┌─────────────────────────────────────┐
│         MABLoadBalancer.API         │
│ ┌─────────────────────────────────┐ │
│ │       LoadBalancerService       │ │
│ │  ┌──────────┐  ┌─────────────┐  │ │
│ │  │ MAB      │  │ Round Robin │  │ │
│ │  │ Strategy │  │ Strategy    │  │ │
│ │  └──────────┘  └─────────────┘  │ │
│ └─────────────────────────────────┘ │
└──────────┬──────────────────────────┘
           │ HTTP
    ┌──────┼───────┐
    ▼      ▼       ▼
Worker1  Worker2  Worker3
:5001    :5002    :5003
50-100мс 200-300мс 500-1000мс
```

## Структура проєкту

```
MABLoadBalancer/
├── MABLoadBalancer.API/          # HTTP API балансувальника
│   ├── Controllers/
│   │   ├── LoadBalancerController.cs  # Маршрутизація та пакетне тестування
│   │   └── StatsController.cs         # Статистика та порівняння
│   └── Program.cs
├── MABLoadBalancer.Core/         # Алгоритми та моделі
│   ├── Algorithms/
│   │   ├── IMabAlgorithm.cs           # Інтерфейс алгоритму
│   │   ├── EpsilonGreedyMab.cs        # Epsilon-Greedy
│   │   ├── ThompsonSamplingMab.cs     # Thompson Sampling
│   │   └── UcbAlgorithm.cs            # UCB1
│   ├── Strategies/
│   │   ├── ILoadBalancingStrategy.cs  # Інтерфейс стратегії
│   │   ├── MabStrategy.cs             # Обгортка для будь-якого IMabAlgorithm
│   │   └── RoundRobinStrategy.cs      # Базова стратегія
│   ├── Models/
│   │   ├── WorkerNode.cs              # Стан та метрики воркера
│   │   ├── RequestResult.cs           # Результат запиту
│   │   └── LoadBalancerStats.cs       # Агрегована статистика
│   └── Services/
│       └── LoadBalancerService.cs     # Оркестрація маршрутизації
└── MABLoadBalancer.Workers/      # Симульовані бекенд-воркери
    └── Controllers/
        └── WorkerController.cs        # /api/worker, /risky, /compute
```

## Запуск локально

**Вимоги:** .NET 10 SDK

## Запуск через Docker

```bash
cd MABLoadBalancer
docker compose up --build
```

API доступне за адресою **http://localhost:5050**.

### Схема запуску в Docker

```mermaid
flowchart TB
    User[Користувач або React Dashboard]
    Compose[Docker Compose<br/>docker compose up --build]
    Host[Хост-комп'ютер<br/>localhost:5050]

    subgraph Network[mab-network<br/>Docker bridge network]
        API[api container<br/>ASP.NET Core API<br/>порт 5000]
        Fast[worker-fast container<br/>Fast Worker<br/>порт 5000]
        Medium[worker-medium container<br/>Medium Worker<br/>порт 5000]
        Slow[worker-slow container<br/>Slow Worker<br/>порт 5000]
    end

    User -->|HTTP запит| Host
    Host -->|5050:5000| API
    Compose -.->|створює та запускає| Network

    API -->|http://worker-fast:5000| Fast
    API -->|http://worker-medium:5000| Medium
    API -->|http://worker-slow:5000| Slow

    Fast -.->|50-100 мс| API
    Medium -.->|200-300 мс| API
    Slow -.->|500-1000 мс| API
```

### Як працює Docker-мережа (на localhost)

- `docker compose up --build` створює образи та запускає чотири контейнери: API і три worker-сервіси.
- Усі контейнери підключені до спільної Docker bridge-мережі `mab-network`.
- API звертається до worker-сервісів за іменами Docker Compose: `worker-fast`, `worker-medium` і `worker-slow`.
- Внутрішній порт кожного контейнера - `5000`. Однакові порти не конфліктують, оскільки контейнери ізольовані один від одного.
- Лише API має зовнішнє відображення порту: `5050:5000`.
- Тому з хост-комп'ютера API доступне через `http://localhost:5050`, а worker-сервіси напряму назовні не відкриваються.
- API маршрутизує запити до worker-сервісів, вимірює latency та success rate і передає ці дані MAB-алгоритму.

## Довідник API

### Swagger UI

Доступний за адресою `http://localhost:5000/swagger` (локально) або `http://localhost:5050/swagger` (Docker).

### Балансувальник

| Метод  | Ендпоінт                         | Опис                                            |
| ------ | -------------------------------- | ----------------------------------------------- |
| `POST` | `/api/loadbalancer/request`      | Надіслати один запит                            |
| `POST` | `/api/loadbalancer/batch`        | Запустити пакет запитів                         |
| `POST` | `/api/loadbalancer/compare`      | Запустити всі стратегії та порівняти результати |
| `GET`  | `/api/loadbalancer/strategies`   | Список зареєстрованих стратегій                 |
| `GET`  | `/api/loadbalancer/workers`      | Список воркерів та їхній стан                   |
| `POST` | `/api/loadbalancer/reset`        | Скинути всю статистику                          |
| `POST` | `/api/loadbalancer/health-check` | Запустити негайну перевірку здоров'я            |

**Query-параметри для `/request` та `/batch`:**

| Параметр      | За замовчуванням    | Опис                                              |
| ------------- | ------------------- | ------------------------------------------------- |
| `strategy`    | `epsilon-greedy-01` | Ключ стратегії (див. таблицю вище)                |
| `mode`        | `Simple`            | Ендпоінт воркера: `Simple`, `Risky` або `Compute` |
| `count`       | `100`               | (лише batch) Кількість запитів                    |
| `concurrency` | `10`                | (лише batch) Максимум паралельних запитів         |

### Статистика

| Метод | Ендпоінт                | Опис                           |
| ----- | ----------------------- | ------------------------------ |
| `GET` | `/api/stats/{strategy}` | Статистика по стратегії        |
| `GET` | `/api/stats/comparison` | Порівняння алгоритмів поруч    |
| `GET` | `/api/stats/aggregate`  | Загальний огляд усіх стратегій |

## Режими воркерів

Кожен воркер надає три ендпоінти, що симулюють різні типи навантаження:

| Режим     | Ендпоінт                              | Поведінка                                                    |
| --------- | ------------------------------------- | ------------------------------------------------------------ |
| `Simple`  | `GET /api/worker`                     | Фіксована випадкова затримка в межах налаштованого діапазону |
| `Risky`   | `GET /api/worker/risky?errorRate=0.1` | Та сама затримка, але з імовірністю збою                     |
| `Compute` | `GET /api/worker/compute?size=200`    | Множення матриць (CPU-навантажена операція)                  |

## Функція винагороди

Винагорода обернено пропорційна затримці - швидші відповіді отримують більшу винагороду:

$$\text{reward} = \frac{1000}{\text{latencyMs}}$$

Наприклад: 100 мс → винагорода ≈ 10, 1000 мс → винагорода ≈ 1.

Thompson Sampling нормалізує це значення до діапазону [0, 1] (ділить на 10), щоб відповідати бета-розподілу.
