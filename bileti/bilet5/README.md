# ADO.NET + PostgreSQL — Билет №5 (полное решение) + все дополнительные задачи (билеты 1–15)

**Студент:** Черноморов Георгий
**Группа:** РПО 3
**Дата:** 28.11.2026
**Вариант:** Билет №5

> Стек: .NET 8 (ASP.NET Core Minimal API), PostgreSQL 16 (Docker), `Npgsql 8.0.5`, `Dapper 2.1.35`.

---

## Содержание

- [Часть 0. Общие файлы, окружение, запуск](#часть-0-общие-файлы-окружение-запуск)
- [Часть 1. Билет №5 — «HR: сотрудники и отделы»](#часть-1-билет-5--hr-сотрудники-и-отделы)
  - [1.1 Постановка и карта тем](#11-постановка-и-карта-тем)
  - [1.2 Пошаговое выполнение](#12-пошаговое-выполнение)
  - [1.3 init.sql](#13-initsql)
  - [1.4 Program.cs (полностью)](#14-programcs-полностью)
  - [1.5 Разбор каждого эндпоинта](#15-разбор-каждого-эндпоинта)
  - [1.6 Проверка (curl) и ожидаемые ответы](#16-проверка-curl-и-ожидаемые-ответы)
  - [1.7 Теория к защите билета](#17-теория-к-защите-билета)
- [Часть 2. Дополнительные задачи ко всем билетам](#часть-2-дополнительные-задачи-ко-всем-билетам)
  - [Билет 1](#билет-1--интернет-магазин-каталог-товаров) · [Билет 2](#билет-2--банк-счета-и-переводы) · [Билет 3](#билет-3--склад-остатки-и-приход) · [Билет 4](#билет-4--библиотека-книги-и-выдачи) · [Билет 5](#билет-5--hr-сотрудники-и-отделы) · [Билет 6](#билет-6--логистика-доставки) · [Билет 7](#билет-7--форум-посты-и-комментарии) · [Билет 8](#билет-8--аптека-лекарства-и-продажи) · [Билет 9](#билет-9--университет-студенты-и-оценки) · [Билет 10](#билет-10--ресторан-меню-и-заказы) · [Билет 11](#билет-11--авиакомпания-рейсы-и-брони) · [Билет 12](#билет-12--кинотеатр-сеансы-и-билеты) · [Билет 13](#билет-13--почта-посылки-и-трекинг) · [Билет 14](#билет-14--онлайн-курсы-студенты-и-уроки) · [Билет 15](#билет-15--комплексный-заказы-и-склад)
- [Часть 3. Справочники и типовые ошибки](#часть-3-справочники-и-типовые-ошибки)
- [Часть 4. Итоговый чек-лист](#часть-4-итоговый-чек-лист)

---

## Часть 0. Общие файлы, окружение, запуск

### 0.1 Структура проекта

```
MyApp/
├── MyApp.csproj
├── Program.cs
├── Dockerfile
├── docker-compose.yml
└── init.sql
```

Каждый билет — отдельный проект со своим `init.sql`. Код дополнительных задач из части 2 вставляется в `Program.cs` **соответствующего** билета (перед `app.Run()`), а описания `record`/DTO — **в самый конец файла** (в top-level statements типы объявляются после всех операторов).

### 0.2 `MyApp.csproj`

```xml
<Project Sdk="Microsoft.NET.Sdk.Web">
  <PropertyGroup>
    <TargetFramework>net8.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <AssemblyName>MyApp</AssemblyName>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Npgsql" Version="8.0.5" />
    <PackageReference Include="Dapper" Version="2.1.35" />
  </ItemGroup>
</Project>
```

### 0.3 `Dockerfile`

```dockerfile
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY *.csproj .
RUN dotnet restore
COPY . .
RUN dotnet publish -c Release -o /app

FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_URLS=http://+:80
EXPOSE 80
ENTRYPOINT ["dotnet", "MyApp.dll"]
```

### 0.4 `docker-compose.yml` (исправленный: корректный YAML + healthcheck)

В исходном файле сдвинут отступ у `services` и нет ожидания готовности БД — приложение может стартовать раньше, чем Postgres поднимется. Исправленный вариант:

```yaml
services:
  db:
    image: postgres:16
    environment:
      POSTGRES_DB: shopdb
      POSTGRES_USER: postgres
      POSTGRES_PASSWORD: postgres
    ports: ["5432:5432"]
    volumes:
      - ./init.sql:/docker-entrypoint-initdb.d/init.sql
    healthcheck:
      test: ["CMD-SHELL", "pg_isready -U postgres -d shopdb"]
      interval: 3s
      timeout: 3s
      retries: 20

  app:
    build: .
    environment:
      CONN_STRING: "Host=db;Port=5432;Database=shopdb;Username=postgres;Password=postgres;Pooling=true;Minimum Pool Size=1;Maximum Pool Size=20"
    ports: ["8080:80"]
    depends_on:
      db:
        condition: service_healthy
```

> **Важно:** скрипт из `/docker-entrypoint-initdb.d/` выполняется **только при пустом томе данных**. Если меняли `init.sql` — пересоздайте: `docker compose down -v && docker compose up -d --build`.

### 0.5 Команды запуска

```bash
# 1. собрать и поднять
docker compose up -d --build

# 2. посмотреть логи приложения
docker compose logs -f app

# 3. зайти в БД
docker compose exec db psql -U postgres -d shopdb

# 4. пересоздать БД с нуля (после правки init.sql)
docker compose down -v && docker compose up -d --build
```

Локальный запуск без Docker для приложения:

```bash
dotnet restore
export CONN_STRING="Host=localhost;Port=5432;Database=shopdb;Username=postgres;Password=postgres;Pooling=true;Minimum Pool Size=1;Maximum Pool Size=20"
dotnet run
```

---

## Часть 1. Билет №5 — «HR: сотрудники и отделы»

### 1.1 Постановка и карта тем

Требуемые эндпоинты:

| Эндпоинт | Что делает | Какие темы закрывает |
|---|---|---|
| `GET /parallel` | параллельно `Task.WhenAll` получает `count(employees)` и `count(departments)` с замером времени | соединение, команда, **async**, **пул** |
| `POST /raise` | повышение зарплаты отдела | команда, **параметры**, **транзакция**, async |
| `GET /employees` | список сотрудников | **Dapper** |
| `GET /employees/table` | отчёт по сотрудникам | **DataSet / DataAdapter / DataTable** |
| `GET /departments/stats` *(доп. 5.1)* | средняя ЗП и число сотрудников по отделам | Dapper + `GROUP BY` |
| `POST /employees` *(доп. 5.2)* | создание сотрудника с проверкой отдела | `ExecuteScalarAsync` + `INSERT ... RETURNING` |

Все 10 обязательных тем билета покрыты.

### 1.2 Пошаговое выполнение

**Шаг 1. Схема БД.** Две таблицы: `departments` (справочник) и `employees` (FK `dep_id`). Зарплата — `NUMERIC(10,2)`, а не `float`: деньги нельзя хранить в двоичной плавающей точке.

**Шаг 2. Инфраструктура.** Кладём рядом `init.sql`, `Dockerfile`, `docker-compose.yml`, `MyApp.csproj`. Строка подключения берётся из переменной `CONN_STRING`, пул включён (`Pooling=true; Min=1; Max=20`).

**Шаг 3. Каркас приложения.** `dotnet new web`, читаем `cs`, включаем у Dapper сопоставление `snake_case → PascalCase`.

**Шаг 4. `GET /parallel`.** Пишем локальную функцию «открыть соединение → выполнить `COUNT(*)` → закрыть». Сначала прогоняем её последовательно, потом — параллельно через `Task.WhenAll`, оба прогона замеряем `Stopwatch`. Обязательно **два разных соединения**: в Npgsql нет MARS.

**Шаг 5. `POST /raise`.** Открываем соединение → `BeginTransactionAsync` → проверка существования отдела → `UPDATE` с параметрами → `CommitAsync`; в `catch` — `RollbackAsync`.

**Шаг 6. `GET /employees`.** Dapper `QueryAsync<EmployeeDto>` — маппинг в типизированный DTO.

**Шаг 7. `GET /employees/table`.** `NpgsqlDataAdapter.Fill(DataSet)` → `DataTable` → `Select`/`Compute` → JSON. Это «отсоединённый» слой: соединение уже закрыто, а данные живут в памяти.

**Шаг 8. Доп. задачи.** `GET /departments/stats` (агрегаты + Dapper) и `POST /employees` (проверка → вставка).

**Шаг 9. Проверка.** `docker compose up -d --build`, прогоняем curl-сценарии из §1.6, в том числе проверку откатов и `404`.

### 1.3 `init.sql`

```sql
CREATE TABLE departments (
    id   SERIAL PRIMARY KEY,
    name VARCHAR(100) NOT NULL
);

CREATE TABLE employees (
    id     SERIAL PRIMARY KEY,
    dep_id INT REFERENCES departments(id),
    name   VARCHAR(100) NOT NULL,
    salary NUMERIC(10,2) NOT NULL
);

INSERT INTO departments (name) VALUES ('IT'), ('HR');

INSERT INTO employees (dep_id, name, salary) VALUES
    (1, 'Иван',  80000),
    (1, 'Пётр',  95000),   -- добавлено, чтобы GROUP BY и повышение были нагляднее
    (2, 'Мария', 70000);

-- отдел без сотрудников: нужен, чтобы показать разницу COUNT(*) и COUNT(e.id)
INSERT INTO departments (name) VALUES ('Sales');
```

### 1.4 `Program.cs` (полностью)

```csharp
using System.Data;
using System.Diagnostics;
using System.Globalization;
using Dapper;
using Npgsql;
using NpgsqlTypes;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

string cs = Environment.GetEnvironmentVariable("CONN_STRING")
    ?? "Host=localhost;Port=5432;Database=shopdb;Username=postgres;Password=postgres;" +
       "Pooling=true;Minimum Pool Size=1;Maximum Pool Size=20";

// dep_id -> DepId, created_at -> CreatedAt и т.д.
DefaultTypeMap.MatchNamesWithUnderscores = true;

// ============================================================
// 1) GET /parallel — пул + асинхронность + Task.WhenAll + Stopwatch
// ============================================================
app.MapGet("/parallel", async () =>
{
    // Прогрев пула: первое физическое подключение дорогое (TCP + auth),
    // без прогрева замер был бы некорректным.
    await using (var warm = new NpgsqlConnection(cs))
        await warm.OpenAsync();

    // Каждое подключение берётся из пула и возвращается в пул при Dispose.
    static async Task<long> CountAsync(string cs, string sql)
    {
        await using var conn = new NpgsqlConnection(cs);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.CommandTimeout = 30;
        return (long)(await cmd.ExecuteScalarAsync())!;   // COUNT(*) -> bigint -> long
    }

    // --- последовательно ---
    var swSeq = Stopwatch.StartNew();
    long empSeq = await CountAsync(cs, "SELECT COUNT(*) FROM employees");
    long depSeq = await CountAsync(cs, "SELECT COUNT(*) FROM departments");
    swSeq.Stop();

    // --- параллельно: два РАЗНЫХ соединения (MARS в PostgreSQL/Npgsql нет) ---
    var swPar = Stopwatch.StartNew();
    Task<long> tEmp = CountAsync(cs, "SELECT COUNT(*) FROM employees");
    Task<long> tDep = CountAsync(cs, "SELECT COUNT(*) FROM departments");
    await Task.WhenAll(tEmp, tDep);
    swPar.Stop();

    return Results.Ok(new
    {
        employees    = tEmp.Result,     // после WhenAll обращения к Result безопасны
        departments  = tDep.Result,
        sequentialMs = swSeq.ElapsedMilliseconds,
        parallelMs   = swPar.ElapsedMilliseconds,
        sequentialCheck = empSeq + depSeq,   // просто чтобы использовать переменные
        pool = "Pooling=true; Min=1; Max=20",
        note = "На COUNT(*) разница мала: запросы быстрее, чем накладные расходы. " +
               "Для наглядности замените SQL на SELECT COUNT(*) FROM employees, pg_sleep(0.3)."
    });
});

// ============================================================
// 2) POST /raise — транзакция + параметры + ExecuteNonQueryAsync
// ============================================================
app.MapPost("/raise", async (Raise r) =>
{
    if (r.Delta == 0)
        return Results.BadRequest(new { error = "Delta не должна быть 0" });

    await using var conn = new NpgsqlConnection(cs);
    await conn.OpenAsync();

    await using var tx = await conn.BeginTransactionAsync();
    try
    {
        // 2.1 проверяем отдел внутри той же транзакции
        await using (var check = new NpgsqlCommand(
            "SELECT COUNT(1) FROM departments WHERE id = @id", conn, tx))
        {
            check.Parameters.AddWithValue("id", r.DepId);
            long exists = (long)(await check.ExecuteScalarAsync())!;
            if (exists == 0)
            {
                await tx.RollbackAsync();
                return Results.NotFound(new { error = $"Отдел id={r.DepId} не найден" });
            }
        }

        // 2.2 массовое обновление с параметрами (защита от SQL-инъекций)
        await using var upd = new NpgsqlCommand(
            "UPDATE employees SET salary = salary + @delta WHERE dep_id = @depId", conn, tx);
        upd.Parameters.Add("delta", NpgsqlDbType.Numeric).Value = r.Delta;
        upd.Parameters.AddWithValue("depId", r.DepId);

        int affected = await upd.ExecuteNonQueryAsync();

        await tx.CommitAsync();
        return Results.Ok(new { affectedRows = affected, message = "Зарплаты повышены" });
    }
    catch (Exception ex)
    {
        await tx.RollbackAsync();   // откатываем всё: частичного повышения не будет
        return Results.Problem($"Транзакция откатана: {ex.Message}", statusCode: 500);
    }
    // DisposeAsync транзакции без Commit тоже делает Rollback — «страховка»
});

// ============================================================
// 3) GET /employees — Dapper, типизированный маппинг
// ============================================================
app.MapGet("/employees", async () =>
{
    await using var conn = new NpgsqlConnection(cs);   // Dapper сам откроет/закроет
    var rows = await conn.QueryAsync<EmployeeDto>(
        "SELECT id, dep_id, name, salary FROM employees ORDER BY id");
    return Results.Ok(rows);
});

// ============================================================
// 4) GET /employees/table — DataSet / DataAdapter / DataTable
// ============================================================
app.MapGet("/employees/table", (decimal? minSalary) =>
{
    using var conn = new NpgsqlConnection(cs);
    using var da = new NpgsqlDataAdapter(
        "SELECT id, dep_id, name, salary FROM employees ORDER BY id", conn);

    // подтянуть и первичный ключ (полезно для последующего Update)
    da.MissingSchemaAction = MissingSchemaAction.AddWithKey;

    var ds = new DataSet("hr");
    da.Fill(ds, "employees");        // Fill сам открывает и закрывает соединение
    var dt = ds.Tables["employees"]!;

    // фильтрация уже в памяти, без обращения к БД (отсоединённая модель)
    string filter = minSalary.HasValue
        ? "salary >= " + minSalary.Value.ToString(CultureInfo.InvariantCulture)
        : string.Empty;

    DataRow[] selected = dt.Select(filter, "salary DESC");

    var rows = selected.Select(row => new
    {
        Id     = row.Field<int>("id"),
        DepId  = row.Field<int?>("dep_id"),
        Name   = row.Field<string>("name"),
        Salary = row.Field<decimal>("salary")
    }).ToList();

    return Results.Ok(new
    {
        tables      = ds.Tables.Cast<DataTable>().Select(t => t.TableName),
        columns     = dt.Columns.Cast<DataColumn>()
                        .Select(c => $"{c.ColumnName}:{c.DataType.Name}"),
        primaryKey  = dt.PrimaryKey.Select(c => c.ColumnName),
        totalRows   = dt.Rows.Count,
        filter      = string.IsNullOrEmpty(filter) ? "(нет)" : filter,
        filteredRows= selected.Length,
        sumSalary   = dt.Compute("SUM(salary)", filter),   // агрегат по DataTable
        avgSalary   = dt.Compute("AVG(salary)", filter),
        rows
    });
});

// ============================================================
// ДОП. 5.1 GET /departments/stats — GROUP BY + Dapper
// ============================================================
app.MapGet("/departments/stats", async () =>
{
    await using var conn = new NpgsqlConnection(cs);
    const string sql = @"
        SELECT d.id                              AS DepartmentId,
               d.name                            AS DepartmentName,
               COUNT(e.id)                       AS EmpCount,
               COALESCE(ROUND(AVG(e.salary), 2), 0) AS AvgSalary
        FROM departments d
        LEFT JOIN employees e ON e.dep_id = d.id
        GROUP BY d.id, d.name
        ORDER BY d.id";

    var stats = await conn.QueryAsync<DepartmentStats>(sql);
    return Results.Ok(stats);
});

// ============================================================
// ДОП. 5.2 POST /employees — проверка отдела, затем INSERT
// ============================================================
app.MapPost("/employees", async (AddEmpReq req) =>
{
    // (1) валидация, не требующая БД
    if (string.IsNullOrWhiteSpace(req.Name))
        return Results.BadRequest(new { error = "Name обязателен" });
    if (req.Salary < 0)
        return Results.BadRequest(new { error = "Salary не может быть отрицательной" });

    await using var conn = new NpgsqlConnection(cs);
    await conn.OpenAsync();

    // (2) проверка ссылки: SELECT COUNT(1) -> ExecuteScalarAsync
    await using (var check = new NpgsqlCommand(
        "SELECT COUNT(1) FROM departments WHERE id = @id", conn))
    {
        check.Parameters.AddWithValue("id", req.DepId);
        long exists = (long)(await check.ExecuteScalarAsync())!;
        if (exists == 0)
            return Results.NotFound(new { error = $"Отдел id={req.DepId} не найден" });
    }

    // (3) вставка, RETURNING id -> ExecuteScalarAsync
    await using var ins = new NpgsqlCommand(@"
        INSERT INTO employees (dep_id, name, salary)
        VALUES (@depId, @name, @salary)
        RETURNING id", conn);
    ins.Parameters.AddWithValue("depId", req.DepId);
    ins.Parameters.AddWithValue("name",  req.Name);
    ins.Parameters.Add("salary", NpgsqlDbType.Numeric).Value = req.Salary;

    int newId = (int)(await ins.ExecuteScalarAsync())!;
    return Results.Created($"/employees/{newId}",
        new { id = newId, message = "Сотрудник добавлен" });
});

app.Run();

// ===================== модели =====================
record Raise(int DepId, decimal Delta);
record AddEmpReq(int DepId, string Name, decimal Salary);

class EmployeeDto
{
    public int Id { get; set; }
    public int? DepId { get; set; }      // FK допускает NULL
    public string Name { get; set; } = "";
    public decimal Salary { get; set; }
}

class DepartmentStats
{
    public int DepartmentId { get; set; }
    public string DepartmentName { get; set; } = "";
    public long EmpCount { get; set; }    // COUNT -> bigint
    public decimal AvgSalary { get; set; } // AVG(numeric) -> numeric
}
```

### 1.5 Разбор каждого эндпоинта

#### `GET /parallel` — пул и асинхронность

* **Почему два соединения.** одно соединение Npgsql = одна «полоса» к серверу; вторая команда на нём же получит `NpgsqlOperationInProgressException`. MARS в PostgreSQL нет, поэтому `Task.WhenAll` корректен только с двумя `NpgsqlConnection`.
* **Что делает пул.** `OpenAsync()` при `Pooling=true` не поднимает TCP+аутентификацию, а берёт готовый коннектор из пула; `DisposeAsync()` не закрывает сокет, а возвращает его в пул. Поэтому «два соединения» в коде — это два **логических** объекта над двумя физическими из пула.
* **Зачем прогрев.** первый `Open` создаёт физическое соединение (десятки мс), последующие — микросекунды. Без прогрева `sequentialMs` был бы завышен и сравнение врало.
* **Честность замера.** `COUNT(*)` на трёх строках выполняется быстрее, чем стоит оркестрация задач, поэтому `parallelMs ≈ sequentialMs`. Чтобы **увидеть** выигрыш, добавьте задержку в SQL:
  ```sql
  SELECT COUNT(*) FROM employees, pg_sleep(0.3)
  ```
  тогда последовательно ≈ 600 мс, параллельно ≈ 300 мс.
* `await Task.WhenAll(...)` вместо `.Wait()`/`.Result` до завершения — не блокируем поток пула потоков, нет риска дедлока; после `WhenAll` чтение `tEmp.Result` безопасно (задачи уже завершены).
* Проверить пул со стороны сервера:
  ```sql
  SELECT count(*), state FROM pg_stat_activity WHERE datname='shopdb' GROUP BY state;
  ```

#### `POST /raise` — транзакция и параметры

* `BeginTransactionAsync()` → `BEGIN`; все команды создаются с **третьим аргументом** `tx`. Команда без привязки к транзакции на том же соединении упадёт («operation not allowed outside the transaction»/выполнится вне транзакции) — это классическая ошибка.
* **Атомарность:** либо все зарплаты отдела выросли, либо ни одна. При исключении — `RollbackAsync()`, а `await using` дополнительно гарантирует откат, если `Commit` не был вызван.
* **Параметры** `@delta`, `@depId` — это не «экранирование строк», а отдельная передача значений в протоколе: инъекция невозможна, план запроса переиспользуется. Для денег явно указываем `NpgsqlDbType.Numeric`.
* `ExecuteNonQueryAsync()` возвращает число затронутых строк — это готовый счётчик «скольким подняли».
* `404` для несуществующего отдела делаем **до** `UPDATE`, чтобы не гонять бессмысленную запись.

#### `GET /employees` — Dapper

* `QueryAsync<EmployeeDto>` сам открывает соединение (если закрыто), выполняет команду, маппит колонки в свойства и закрывает соединение.
* `DefaultTypeMap.MatchNamesWithUnderscores = true` решает проблему `dep_id` → `DepId`; альтернатива — алиасы в SQL: `SELECT dep_id AS "DepId"`.
* DTO — класс с сеттерами (не `record` с позиционным конструктором): Dapper гарантированно маппит через свойства, а не подбирает конструктор.
* `salary` → `decimal`, `id` → `int`, `dep_id` → `int?`.

#### `GET /employees/table` — DataSet / DataAdapter / DataTable

* `NpgsqlDataAdapter` — «мост» между БД и отсоединённым кэшем. Внутри него `SelectCommand`; `Fill(ds, "employees")` сам открывает соединение, читает `DataReader`, наполняет `DataTable` и **закрывает** соединение.
* `DataSet` — контейнер таблиц (+ связей `DataRelation`), `DataTable` — таблица в памяти с колонками, строками, ключами и состояниями строк (`RowState`).
* `dt.Select(filter, sort)` и `dt.Compute("SUM(salary)", filter)` работают **без БД** — в этом смысл отсоединённой модели.
* `MissingSchemaAction.AddWithKey` подтягивает первичный ключ — без него `DataAdapter.Update` не сможет однозначно идентифицировать строку.
* `DataTable.Select` **не параметризуется**: язык фильтров — не SQL, параметров там нет. Здесь фильтр строится из `decimal` с `InvariantCulture` (запятая/точка и culture-атаки исключены). Для строковых значений так делать нельзя — см. задачу 15.2.
* `DataTable`/`DataSet` не сериализуются `System.Text.Json` «из коробки» осмысленно — поэтому проекция в анонимный тип через `row.Field<T>()`.

### 1.6 Проверка (curl) и ожидаемые ответы

```bash
BASE=http://localhost:8080

# 1. пул + параллельность
curl -s $BASE/parallel
# {"employees":3,"departments":3,"sequentialMs":1,"parallelMs":0, ...}

# 2. повышение зарплаты отдела 1 на 5000
curl -s -X POST $BASE/raise -H "Content-Type: application/json" \
     -d '{"depId":1,"delta":5000}'
# {"affectedRows":2,"message":"Зарплаты повышены"}

# 2b. несуществующий отдел -> 404
curl -i -s -X POST $BASE/raise -H "Content-Type: application/json" \
     -d '{"depId":999,"delta":5000}'

# 3. Dapper
curl -s $BASE/employees
# [{"id":1,"depId":1,"name":"Иван","salary":85000.00}, ...]

# 4. DataTable + фильтр в памяти
curl -s "$BASE/employees/table?minSalary=80000"
# {"totalRows":3,"filter":"salary >= 80000","filteredRows":2,"sumSalary":180000.00, ...}

# доп. 5.1
curl -s $BASE/departments/stats
# [{"departmentId":1,"departmentName":"IT","empCount":2,"avgSalary":90000.00},
#  {"departmentId":2,"departmentName":"HR","empCount":1,"avgSalary":70000.00},
#  {"departmentId":3,"departmentName":"Sales","empCount":0,"avgSalary":0}]

# доп. 5.2 — успех (201) и 404
curl -i -s -X POST $BASE/employees -H "Content-Type: application/json" \
     -d '{"depId":2,"name":"Ольга","salary":65000}'
curl -i -s -X POST $BASE/employees -H "Content-Type: application/json" \
     -d '{"depId":777,"name":"Ошибка","salary":1}'
```

**Проверка отката транзакции** (обязательно для защиты): временно добавьте после `UPDATE` строку `throw new Exception("test");`, вызовите `/raise` и убедитесь, что зарплаты **не изменились**:

```bash
docker compose exec db psql -U postgres -d shopdb -c "SELECT id,name,salary FROM employees;"
```

### 1.7 Теория к защите билета

| Вопрос | Короткий ответ |
|---|---|
| Что такое пул соединений | кэш физических подключений на пару «строка подключения + процесс»; `Open` = аренда, `Dispose` = возврат. Экономит TCP/TLS/auth (десятки мс). |
| Почему `await using`, а не `using` | `DisposeAsync` не блокирует поток при возврате/закрытии соединения и при откате транзакции. |
| Что если не вызвать `Dispose` | соединение не вернётся в пул → при `Max Pool Size=20` 21-й запрос получит `NpgsqlException: The connection pool has been exhausted` по таймауту. |
| `ExecuteScalar` / `ExecuteReader` / `ExecuteNonQuery` | первое поле первой строки / поток строк / число затронутых строк. |
| Зачем параметры | защита от инъекций + переиспользование плана + корректные типы (`numeric`, `timestamp`). |
| ACID в `/raise` | A — всё или ничего (`Commit`/`Rollback`), C — FK и `NOT NULL`, I — другие транзакции не видят промежуточных зарплат, D — после `COMMIT` данные в WAL/на диске. |
| Уровень изоляции по умолчанию | `READ COMMITTED`. Для «прочитал остаток → изменил» нужен `SELECT ... FOR UPDATE` (см. доп. 3.2, 11.2) или один атомарный `UPDATE ... WHERE`. |
| DataReader vs DataTable | connected, forward-only, минимум памяти / disconnected, фильтрация и правки в памяти, больше памяти. |
| Роль Dapper | микро-ORM: маппинг `IDataReader` → объекты, параметры из анонимного объекта; SQL остаётся ручным (пишется вручную), никакого change-tracking. |

---

## Часть 2. Дополнительные задачи ко всем билетам

**Как читать эту часть.** Для каждого билета даны только **дополнительные** эндпоинты (сами билеты не реализуются), необходимые правки `init.sql`, объяснение «почему так» и команда проверки. Код вставляется в `Program.cs` соответствующего билета перед `app.Run()`; `cs` — та же строка подключения; предполагаются `using System.Data; using Dapper; using Npgsql; using NpgsqlTypes; using System.Globalization;`. Новые `record` — в конец файла. Исключение: задачи **2.2** и **13.2** по условию *расширяют* эндпоинт билета, поэтому там показано его целиком.

---

### Билет 1 — «Интернет-магазин: каталог товаров»

#### Задача 1.1 — `GET /products/stats` (количество + суммарная стоимость)

**Идея:** один запрос с двумя агрегатами → две колонки → нужен `ExecuteReaderAsync`, потому что `ExecuteScalarAsync` вернёт **только первую колонку первой строки** (то есть только `COUNT`).

```csharp
app.MapGet("/products/stats", async () =>
{
    await using var conn = new NpgsqlConnection(cs);
    await conn.OpenAsync();

    await using var cmd = new NpgsqlCommand(@"
        SELECT COUNT(*)                 AS total_count,
               COALESCE(SUM(price), 0)  AS total_sum
        FROM products", conn);

    await using var reader = await cmd.ExecuteReaderAsync();
    await reader.ReadAsync();                     // агрегаты без GROUP BY -> ровно 1 строка

    return Results.Ok(new
    {
        count    = reader.GetInt64(0),            // COUNT(*)      -> bigint  -> long
        totalSum = reader.GetDecimal(1)           // SUM(numeric)  -> numeric -> decimal
    });
});
```

**Почему так:**
* `COALESCE(SUM(price), 0)` — на пустой таблице `SUM` возвращает `NULL`, и `GetDecimal` бросил бы `InvalidCastException`/`SqlNullValueException`.
* Агрегаты без `GROUP BY` всегда дают одну строку, поэтому `if (await reader.ReadAsync())` не обязателен, но и не вреден.
* Альтернатива без reader: `SELECT row_to_json(t) FROM (SELECT COUNT(*) c, COALESCE(SUM(price),0) s FROM products) t` и `ExecuteScalar` со строкой JSON — но это «обход», а не решение по подсказке.

**Проверка:** `curl -s localhost:8080/products/stats` → `{"count":3,"totalSum":80000.00}`

#### Задача 1.2 — `PUT /products/{id}/price` (404 через число затронутых строк)

```csharp
app.MapPut("/products/{id}/price", async (int id, PriceReq body) =>
{
    if (body.NewPrice < 0)
        return Results.BadRequest(new { error = "Цена не может быть отрицательной" });

    await using var conn = new NpgsqlConnection(cs);
    await conn.OpenAsync();

    await using var cmd = new NpgsqlCommand(
        "UPDATE products SET price = @price WHERE id = @id", conn);
    cmd.Parameters.Add("price", NpgsqlDbType.Numeric).Value = body.NewPrice;
    cmd.Parameters.AddWithValue("id", id);

    int affected = await cmd.ExecuteNonQueryAsync();   // 0 = ни одна строка не подошла
    return affected == 0
        ? Results.NotFound(new { error = $"Товар id={id} не найден" })
        : Results.Ok(new { id, newPrice = body.NewPrice, affectedRows = affected });
});
```

```csharp
record PriceReq(decimal NewPrice);   // в конец Program.cs
```

**Почему так:**
* Отдельный `SELECT` для проверки существования не нужен: `UPDATE ... WHERE id=@id` **сам** сообщит `0`, если товара нет. Это один round-trip вместо двух и отсутствие гонки «проверил → товар удалили → обновил».
* В PostgreSQL `ExecuteNonQuery` возвращает число строк, обработанных `WHERE`, а не «число реально изменившихся значений»: если новая цена равна старой, вернётся `1` — и это правильно (товар существует).
* Валидация цены — до обращения к БД.

**Проверка:**
```bash
curl -i -X PUT "localhost:8080/products/1/price" -H "Content-Type: application/json" -d '{"newPrice":79000}'
curl -i -X PUT "localhost:8080/products/999/price" -H "Content-Type: application/json" -d '{"newPrice":1}' # 404
```

---

### Билет 2 — «Банк: счета и переводы»

#### Задача 2.1 — `GET /accounts/{id}/history` (нужна таблица `transfers`)

**Шаг 1. Расширяем `init.sql`** (данных об истории в схеме билета нет — их неоткуда взять):

```sql
CREATE TABLE transfers (
    id              SERIAL PRIMARY KEY,
    from_account_id INT NOT NULL REFERENCES accounts(id),
    to_account_id   INT NOT NULL REFERENCES accounts(id),
    amount          NUMERIC(12,2) NOT NULL CHECK (amount > 0),
    created_at      TIMESTAMP NOT NULL DEFAULT NOW(),
    CHECK (from_account_id <> to_account_id)     -- та же бизнес-правило, что и в 2.2
);

CREATE INDEX ix_transfers_from ON transfers(from_account_id, created_at DESC);
CREATE INDEX ix_transfers_to   ON transfers(to_account_id,   created_at DESC);

INSERT INTO transfers (from_account_id, to_account_id, amount) VALUES
    (1, 2, 100.00),
    (2, 1,  50.00),
    (1, 2,  20.00);
```

> После правки `init.sql`: `docker compose down -v && docker compose up -d --build`.
> `CHECK (from_account_id <> to_account_id)` — «последняя линия обороны» на уровне БД, дублирующая проверку в коде.

**Шаг 2. Эндпоинт:**

```csharp
app.MapGet("/accounts/{id}/history", async (int id) =>
{
    await using var conn = new NpgsqlConnection(cs);
    await conn.OpenAsync();

    // счёт существует?
    await using (var check = new NpgsqlCommand(
        "SELECT COUNT(1) FROM accounts WHERE id = @id", conn))
    {
        check.Parameters.AddWithValue("id", id);
        if ((long)(await check.ExecuteScalarAsync())! == 0)
            return Results.NotFound(new { error = $"Счёт id={id} не найден" });
    }

    // один параметр @id используется трижды — Npgsql подставит его во все места
    const string sql = @"
        SELECT t.id,
               t.from_account_id AS FromId,
               t.to_account_id   AS ToId,
               t.amount,
               t.created_at      AS CreatedAt,
               CASE WHEN t.from_account_id = @id THEN 'out' ELSE 'in' END AS Direction,
               CASE WHEN t.from_account_id = @id THEN -t.amount ELSE t.amount END AS SignedAmount
        FROM transfers t
        WHERE t.from_account_id = @id OR t.to_account_id = @id
        ORDER BY t.created_at DESC, t.id DESC";

    var history = await conn.QueryAsync(sql, new { id });
    return Results.Ok(history);
});
```

**Почему так:**
* История — обычный параметризованный `SELECT`; `OR` по двум FK покрывает и входящие, и исходящие переводы.
* Направление и знак суммы удобнее посчитать в SQL (`CASE`), чем в C#: клиент сразу получает готовое представление.
* `ORDER BY created_at DESC, id DESC` — второй ключ обязателен: несколько переводов могут иметь одинаковый `NOW()` (в PostgreSQL `NOW()` фиксирован внутри транзакции).
* Пустая история — это `200 []`, а не `404`; `404` только для несуществующего счёта.
* Индексы по `(account_id, created_at DESC)` делают выборку index-scan.

**Проверка:** `curl -s localhost:8080/accounts/1/history`

#### Задача 2.2 — запрет перевода самому себе **до** открытия транзакции

Показан весь `/transfer`, чтобы было видно **место** валидации: самая первая строка обработчика, до `NpgsqlConnection`/`BeginTransaction`.

```csharp
app.MapPost("/transfer", async (Transfer t) =>
{
    // (1) ВАЛИДАЦИЯ ВХОДНЫХ ДАННЫХ — БД не нужна, транзакция ещё не открыта
    if (t.FromId == t.ToId)
        return Results.BadRequest(new { error = "Нельзя переводить деньги самому себе" });
    if (t.Amount <= 0)
        return Results.BadRequest(new { error = "Сумма должна быть больше 0" });

    // (2) только теперь ресурсы: соединение из пула + транзакция
    await using var conn = new NpgsqlConnection(cs);
    await conn.OpenAsync();
    await using var tx = await conn.BeginTransactionAsync();
    try
    {
        // блокируем счета в порядке возрастания id -> защита от взаимных дедлоков
        await using (var lockCmd = new NpgsqlCommand(
            "SELECT id, balance FROM accounts WHERE id IN (@a, @b) ORDER BY id FOR UPDATE", conn, tx))
        {
            lockCmd.Parameters.AddWithValue("a", Math.Min(t.FromId, t.ToId));
            lockCmd.Parameters.AddWithValue("b", Math.Max(t.FromId, t.ToId));
            await using var rd = await lockCmd.ExecuteReaderAsync();
            var balances = new Dictionary<int, decimal>();
            while (await rd.ReadAsync())
                balances[rd.GetInt32(0)] = rd.GetDecimal(1);

            if (!balances.ContainsKey(t.FromId) || !balances.ContainsKey(t.ToId))
            {
                await tx.RollbackAsync();
                return Results.NotFound(new { error = "Один из счетов не найден" });
            }
            if (balances[t.FromId] < t.Amount)
            {
                await tx.RollbackAsync();
                return Results.BadRequest(new { error = "Недостаточно средств" });
            }
        }

        await using (var dec = new NpgsqlCommand(
            "UPDATE accounts SET balance = balance - @amount WHERE id = @id", conn, tx))
        {
            dec.Parameters.Add("amount", NpgsqlDbType.Numeric).Value = t.Amount;
            dec.Parameters.AddWithValue("id", t.FromId);
            await dec.ExecuteNonQueryAsync();
        }

        await using (var inc = new NpgsqlCommand(
            "UPDATE accounts SET balance = balance + @amount WHERE id = @id", conn, tx))
        {
            inc.Parameters.Add("amount", NpgsqlDbType.Numeric).Value = t.Amount;
            inc.Parameters.AddWithValue("id", t.ToId);
            await inc.ExecuteNonQueryAsync();
        }

        // (3) запись истории — таблица из задачи 2.1
        await using (var log = new NpgsqlCommand(@"
            INSERT INTO transfers (from_account_id, to_account_id, amount)
            VALUES (@f, @to, @amount)", conn, tx))
        {
            log.Parameters.AddWithValue("f", t.FromId);
            log.Parameters.AddWithValue("to", t.ToId);
            log.Parameters.Add("amount", NpgsqlDbType.Numeric).Value = t.Amount;
            await log.ExecuteNonQueryAsync();
        }

        await tx.CommitAsync();
        return Results.Ok(new { message = "Перевод выполнен" });
    }
    catch
    {
        await tx.RollbackAsync();
        throw;
    }
});
```

**Почему валидация именно здесь:**
* `FromId == ToId` — чисто синтаксическая/бизнес-проверка входных данных: БД для неё не нужна. Ставим её **первой**, чтобы не занимать соединение из пула, не открывать транзакцию и не держать блокировки строк ради заведомо некорректного запроса.
* Порядок проверок в обработчике: *валидация формата → открытие соединения → транзакция → блокировки (`FOR UPDATE`) → проверки состояния данных → изменения → commit*.
* Всё, что зависит от **состояния БД** (баланс, существование счетов), проверяется уже **внутри** транзакции и **под блокировкой**, иначе возможен race condition.

**Проверка:**
```bash
curl -i -X POST localhost:8080/transfer -H "Content-Type: application/json" \
     -d '{"fromId":1,"toId":1,"amount":10}'   # 400, ни одного запроса к БД
```

---

### Билет 3 — «Склад: остатки и приход»

#### Задача 3.1 — `GET /inventory/low?threshold=`

```csharp
app.MapGet("/inventory/low", async (int? threshold) =>
{
    if (threshold is null)
        return Results.BadRequest(new { error = "Укажите параметр threshold, например ?threshold=60" });
    if (threshold < 0)
        return Results.BadRequest(new { error = "threshold не может быть отрицательным" });

    await using var conn = new NpgsqlConnection(cs);
    await conn.OpenAsync();

    await using var cmd = new NpgsqlCommand(
        "SELECT id, name, qty FROM inventory WHERE qty < @threshold ORDER BY qty, id", conn);
    cmd.Parameters.AddWithValue("threshold", threshold.Value);

    await using var reader = await cmd.ExecuteReaderAsync();
    var items = new List<object>();
    while (await reader.ReadAsync())
        items.Add(new
        {
            id    = reader.GetInt32(0),
            name  = reader.GetString(1),
            qty   = reader.GetInt32(2)
        });

    return Results.Ok(new { threshold = threshold.Value, count = items.Count, items });
});
```

**Почему так:**
* `int?` + явная проверка → **400 Bad Request** с понятным сообщением. Вариант «молча подставить default» скрывает ошибку клиента; вариант `int threshold` (обязательный) в Minimal API при отсутствии параметра даст `400` автоматически, но сообщение будет менее дружелюбным.
* Порог — **параметр**, а не конкатенация: даже для `int` это правило хорошего тона (переиспользование плана, единый стиль).
* Пустой результат — `200` с `count: 0`.

**Проверка:** `curl -s "localhost:8080/inventory/low?threshold=60"`; без параметра → `400`.

#### Задача 3.2 — `POST /inventory/consume` (остаток не уходит в минус)

```csharp
app.MapPost("/inventory/consume", async (ConsumeReq req) =>
{
    if (req.Delta <= 0)
        return Results.BadRequest(new { error = "Delta должна быть больше 0" });

    await using var conn = new NpgsqlConnection(cs);
    await conn.OpenAsync();
    await using var tx = await conn.BeginTransactionAsync();
    try
    {
        // 1) читаем остаток ПОД БЛОКИРОВКОЙ строки
        await using var check = new NpgsqlCommand(
            "SELECT qty FROM inventory WHERE id = @id FOR UPDATE", conn, tx);
        check.Parameters.AddWithValue("id", req.Id);

        object? raw = await check.ExecuteScalarAsync();
        if (raw is null)
        {
            await tx.RollbackAsync();
            return Results.NotFound(new { error = $"Товар id={req.Id} не найден" });
        }

        int qty = (int)raw;
        if (qty < req.Delta)
        {
            await tx.RollbackAsync();
            return Results.Conflict(new { error = "Недостаточно остатка", available = qty });
        }

        // 2) списание
        await using var upd = new NpgsqlCommand(
            "UPDATE inventory SET qty = qty - @delta WHERE id = @id", conn, tx);
        upd.Parameters.AddWithValue("delta", req.Delta);
        upd.Parameters.AddWithValue("id", req.Id);
        await upd.ExecuteNonQueryAsync();

        // 3) лог движения (отрицательная delta) — в той же транзакции
        await using var log = new NpgsqlCommand(
            "INSERT INTO movements (inventory_id, delta) VALUES (@id, @delta)", conn, tx);
        log.Parameters.AddWithValue("id", req.Id);
        log.Parameters.AddWithValue("delta", -req.Delta);
        await log.ExecuteNonQueryAsync();

        await tx.CommitAsync();
        return Results.Ok(new { id = req.Id, left = qty - req.Delta });
    }
    catch
    {
        await tx.RollbackAsync();
        throw;
    }
});
```

```csharp
record ConsumeReq(int Id, int Delta);
```

**Что произойдёт без транзакции/блокировки и как это предотвращено:**
* Без транзакции между `SELECT qty` и `UPDATE` другой запрос может списать товар → **lost update** и уход остатка в минус (классическая гонка «check-then-act»).
* `SELECT ... FOR UPDATE` внутри транзакции берёт row-level lock: параллельная транзакция, дошедшая до этой же строки, **ждёт** нашего `COMMIT`/`ROLLBACK`. Проверка и списание становятся атомарными.
* Уровень `READ COMMITTED` + `FOR UPDATE` достаточен; без `FOR UPDATE` один лишь `BEGIN` **не** спасает.
* Альтернатива в **один** запрос (без явной блокировки, атомарно за счёт самого `UPDATE`):
  ```sql
  UPDATE inventory SET qty = qty - @delta
  WHERE id = @id AND qty >= @delta;
  ```
  `ExecuteNonQueryAsync() == 0` → либо товара нет, либо остатка не хватает (различить можно дополнительным `SELECT`). PostgreSQL при конкурентном обновлении перечитает строку после блокировки и перепроверит условие `qty >= @delta`.
* Ещё надёжнее — belt-and-braces на уровне схемы: `ALTER TABLE inventory ADD CONSTRAINT qty_non_negative CHECK (qty >= 0);` тогда даже ошибочный код получит `23514`.
* Списание и запись в `movements` — в одной транзакции: не может остаться списание без лога.

**Проверка:**
```bash
curl -i -X POST localhost:8080/inventory/consume -H "Content-Type: application/json" -d '{"id":2,"delta":10}'  # 200, left 40
curl -i -X POST localhost:8080/inventory/consume -H "Content-Type: application/json" -d '{"id":2,"delta":999}' # 409
```

---

### Билет 4 — «Библиотека: книги и выдачи»

#### Задача 4.1 — `POST /books/return` (увеличить `copies` + удалить `loans`)

```csharp
app.MapPost("/books/return", async (ReturnReq req) =>
{
    await using var conn = new NpgsqlConnection(cs);
    await conn.OpenAsync();
    await using var tx = await conn.BeginTransactionAsync();
    try
    {
        // 1) находим выдачу и блокируем её строку, чтобы двойной возврат не прошёл
        await using var get = new NpgsqlCommand(
            "SELECT book_id FROM loans WHERE id = @id FOR UPDATE", conn, tx);
        get.Parameters.AddWithValue("id", req.LoanId);

        object? raw = await get.ExecuteScalarAsync();
        if (raw is null)
        {
            await tx.RollbackAsync();
            return Results.NotFound(new { error = $"Выдача id={req.LoanId} не найдена" });
        }
        int bookId = (int)raw;

        // 2) удаляем выдачу
        await using var del = new NpgsqlCommand("DELETE FROM loans WHERE id = @id", conn, tx);
        del.Parameters.AddWithValue("id", req.LoanId);
        int deleted = await del.ExecuteNonQueryAsync();
        if (deleted == 0)                       // страховка
        {
            await tx.RollbackAsync();
            return Results.NotFound(new { error = "Выдача уже закрыта" });
        }

        // 3) возвращаем копию на полку
        await using var inc = new NpgsqlCommand(
            "UPDATE books SET copies = copies + 1 WHERE id = @id", conn, tx);
        inc.Parameters.AddWithValue("id", bookId);
        await inc.ExecuteNonQueryAsync();

        await tx.CommitAsync();
        return Results.Ok(new { loanId = req.LoanId, bookId, message = "Книга возвращена" });
    }
    catch
    {
        await tx.RollbackAsync();
        throw;
    }
});
```

```csharp
record ReturnReq(int LoanId);
```

**Почему две команды только вместе:**
* Если выполнится `UPDATE books`, а `DELETE FROM loans` упадёт — книга «на полке», но выдача висит: `copies` завышен, книгу можно выдать дважды → рассинхронизация учёта. Обратный порядок без транзакции даёт выдачу, удалённую без возврата копии (книга «теряется»).
* Транзакция даёт «всё или ничего»: при любом исключении `RollbackAsync` возвращает исходное состояние обеих таблиц.
* Порядок «сначала `DELETE` из дочерней таблицы, потом `UPDATE` родительской» дополнительно безопасен по FK.
* `FOR UPDATE` + проверка `deleted == 0` защищают от **двойного возврата** одной и той же выдачи при параллельных запросах (иначе `copies` вырастет на 2).

**Проверка:**
```bash
curl -i -X POST localhost:8080/loans -H "Content-Type: application/json" -d '{"bookId":1,"reader":"Ivan"}'
curl -i -X POST localhost:8080/books/return -H "Content-Type: application/json" -d '{"loanId":1}'
curl -i -X POST localhost:8080/books/return -H "Content-Type: application/json" -d '{"loanId":1}' # 404
```

#### Задача 4.2 — `GET /books/available` через Dapper

```csharp
app.MapGet("/books/available", async () =>
{
    await using var conn = new NpgsqlConnection(cs);

    // вариант A: dynamic — вообще без описания типа
    var rows = await conn.QueryAsync(
        "SELECT id, title, copies FROM books WHERE copies > 0 ORDER BY title");

    // проекция в АНОНИМНЫЙ тип (то, о чём подсказка):
    var result = rows.Select(r => new
    {
        Id     = (int)r.id,
        Title  = (string)r.title,
        Copies = (int)r.copies
    });

    return Results.Ok(result);
});
```

Типизированный вариант, если хочется строгости:

```csharp
app.MapGet("/books/available/typed", async () =>
{
    await using var conn = new NpgsqlConnection(cs);
    var books = await conn.QueryAsync<BookDto>(
        "SELECT id, title, copies FROM books WHERE copies > 0 ORDER BY title");
    return Results.Ok(books);
});
// в конец файла: class BookDto { public int Id {get;set;} public string Title {get;set;}=""; public int Copies {get;set;} }
```

**Разбор подсказки про анонимный тип (важный нюанс):**
* `QueryAsync<T>` — **generic-метод**, у него нет перегрузки «прими образец анонимного типа и выведи `T`». Написать `conn.QueryAsync(sql, new { Id = 0, ... })` **нельзя**: второй аргумент — это параметры запроса, а не образец результата.
* Поэтому «не создавать отдельный класс» достигается двумя законными способами: (а) `QueryAsync` без `T` → `IEnumerable<dynamic>` (`DapperRow`) и проекция в анонимный тип через LINQ (код выше); (б) `QueryAsync<BookDto>` с одним переиспользуемым DTO.
* Анонимный тип удобен именно как **форма ответа API** (лишние поля не утекают), а не как тип маппинга Dapper.

**Проверка:** `curl -s localhost:8080/books/available`

---

### Билет 5 — «HR: сотрудники и отделы»

> Реализация уже включена в `Program.cs` из §1.4; здесь — разбор подсказок.

#### Задача 5.1 — `GET /departments/stats`

```csharp
app.MapGet("/departments/stats", async () =>
{
    await using var conn = new NpgsqlConnection(cs);
    const string sql = @"
        SELECT d.id                                AS DepartmentId,
               d.name                              AS DepartmentName,
               COUNT(e.id)                         AS EmpCount,
               COALESCE(ROUND(AVG(e.salary), 2), 0) AS AvgSalary
        FROM departments d
        LEFT JOIN employees e ON e.dep_id = d.id
        GROUP BY d.id, d.name
        ORDER BY d.id";
    return Results.Ok(await conn.QueryAsync<DepartmentStats>(sql));
});
```

**Поля в ответе и почему именно они:**

| Поле | Тип .NET | Источник |
|---|---|---|
| `DepartmentId` | `int` | `d.id` — чтобы клиент мог ссылаться на отдел |
| `DepartmentName` | `string` | `d.name` — человекочитаемое имя |
| `EmpCount` | `long` | `COUNT(e.id)` → `bigint` |
| `AvgSalary` | `decimal` | `AVG(numeric)` → `numeric`, `ROUND(...,2)` — 2 знака |

* `GROUP BY d.id, d.name` (эквивалент подсказки `GROUP BY dep_id`, но со стороны справочника) — группируем по отделу, а не по сотруднику.
* **`LEFT JOIN`, а не `JOIN`**: отделы без сотрудников тоже должны попасть в отчёт (`EmpCount = 0`).
* **`COUNT(e.id)`, а не `COUNT(*)`**: при `LEFT JOIN` пустой отдел даёт одну строку с `NULL`, и `COUNT(*)` вернул бы `1`. `COUNT(e.id)` считает только не-`NULL` → `0`.
* `AVG` по пустой группе = `NULL` → `COALESCE(..., 0)`; иначе в DTO `decimal` пришлось бы делать `decimal?`.
* Алиасы в `SELECT` = имена свойств DTO; Dapper сопоставляет их напрямую (не зависит от `MatchNamesWithUnderscores`).

#### Задача 5.2 — `POST /employees`

Код — в §1.4. **Порядок и его обоснование:**

1. **Валидация без БД** (`Name` не пустой, `Salary >= 0`) — дешевле всего, отказываем сразу.
2. **`SELECT COUNT(1) FROM departments WHERE id=@id` через `ExecuteScalarAsync`** → `long`. Если `0` → **404** и `INSERT` не выполняем.
3. **`INSERT ... RETURNING id` через `ExecuteScalarAsync`** → `int`, ответ **201 Created**.

**Почему сначала `SELECT`, потом `INSERT`:**
* Не используем исключения для управления потоком: без проверки вставка нарушит FK и Npgsql бросит `PostgresException 23503` — это дорого (раскрутка стека) и превращает ожидаемую ошибку клиента в «500-подобную».
* Клиент получает точный semantics: `404` «отдел не найден» вместо невнятного `500`.
* Не тратим работу впустую: не пишем WAL, не жжём значение `SERIAL`-последовательности (при откате «дырки» в id остаются).
* `ExecuteScalar` подходит идеально: результат — одно скалярное значение (`COUNT` или `RETURNING id`).

**Честная оговорка (для сильного ответа):** между `SELECT` и `INSERT` отдел теоретически могут удалить — это гонка. Промышленное решение: обернуть обе команды в одну транзакцию с `SELECT ... FROM departments WHERE id=@id FOR SHARE` (блокировка справочника запрещает удаление) **и/или** ловить `PostgresException { SqlState: "23503" }` и превращать её в `404`. Ограничение FK — единственный по-настоящему надёжный гарант; проверка `SELECT` нужна для дружелюбного API, а не для целостности.

```csharp
catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.ForeignKeyViolation)
{
    return Results.NotFound(new { error = "Отдел не существует (FK)" });
}
```

---

### Билет 6 — «Логистика: доставки»

#### Задача 6.1 — `GET /shipments/count?status=`

```csharp
app.MapGet("/shipments/count", async (string? status) =>
{
    await using var conn = new NpgsqlConnection(cs);
    await conn.OpenAsync();

    NpgsqlCommand cmd;
    if (string.IsNullOrWhiteSpace(status))
    {
        // случай 1: статус не передан — считаем все
        cmd = new NpgsqlCommand("SELECT COUNT(*) FROM shipments", conn);
    }
    else
    {
        // случай 2: считаем по статусу
        cmd = new NpgsqlCommand("SELECT COUNT(*) FROM shipments WHERE status = @status", conn);
        cmd.Parameters.AddWithValue("status", status.Trim());
    }

    await using (cmd)
    {
        long count = (long)(await cmd.ExecuteScalarAsync())!;
        return Results.Ok(new { status = status ?? "(all)", count });
    }
});
```

**Почему так:**
* Две отдельные команды, как в подсказке — не пытаемся склеить `WHERE (@status IS NULL OR status = @status)`: такой «универсальный» запрос мешает планировщику использовать индекс.
* Обе ветки — `ExecuteScalarAsync`: результат один скаляр, `COUNT(*)` → `bigint` → `long` (частая ошибка — `(int)result` → `InvalidCastException`).
* `string.IsNullOrWhiteSpace` покрывает и `?status=`, и `?status=%20`.
* Неизвестный статус → `200 {"count":0}`, а не `404`: коллекция пуста, это не ошибка.

**Проверка:** `curl -s "localhost:8080/shipments/count?status=new"` и `curl -s localhost:8080/shipments/count`

#### Задача 6.2 — `POST /shipments/close-batch` (массив id, одна транзакция)

```csharp
app.MapPost("/shipments/close-batch", async (int[] ids) =>
{
    if (ids is null || ids.Length == 0)
        return Results.BadRequest(new { error = "Передайте непустой массив id" });

    var distinct = ids.Distinct().ToArray();

    await using var conn = new NpgsqlConnection(cs);
    await conn.OpenAsync();
    await using var tx = await conn.BeginTransactionAsync();
    try
    {
        int total = 0;
        // одна команда, переиспользуемая в цикле: меняем только значение параметра
        await using var cmd = new NpgsqlCommand(
            "UPDATE shipments SET status = 'closed' WHERE id = @id", conn, tx);
        var pId = cmd.Parameters.Add("id", NpgsqlDbType.Integer);

        foreach (int id in distinct)
        {
            pId.Value = id;
            int affected = await cmd.ExecuteNonQueryAsync();
            if (affected == 0)                       // UPDATE не нашёл строку
            {
                await tx.RollbackAsync();            // отменяем ВСЁ, включая уже закрытые
                return Results.NotFound(new
                {
                    error = $"Доставка id={id} не найдена — пакет не закрыт",
                    rolledBack = total
                });
            }
            total += affected;
        }

        await tx.CommitAsync();
        return Results.Ok(new { closed = total, message = "Пакет закрыт" });
    }
    catch
    {
        await tx.RollbackAsync();
        throw;
    }
});
```

**Почему так:**
* `ExecuteNonQueryAsync() == 0` — единственный надёжный признак «`UPDATE` не нашёл строку»: исключения при отсутствии строк **не будет**.
* Откат делаем немедленно и явно, до `Commit`, — ранее закрытые доставки возвращаются в исходный статус, «полу-пакета» не остаётся.
* `ids.Distinct()` — чтобы дубликаты в запросе не ломали подсчёт и не создавали лишних итераций.
* Команда создаётся **вне** цикла (подготовленный план + один параметр) — быстрее, чем `new NpgsqlCommand` на каждый id.
* **Оптимизированный вариант одним запросом** (полезно упомянуть на защите):
  ```csharp
  await using var cmd = new NpgsqlCommand(
      "UPDATE shipments SET status='closed' WHERE id = ANY(@ids)", conn, tx);
  cmd.Parameters.Add("ids", NpgsqlDbType.Array | NpgsqlDbType.Integer).Value = distinct;
  int affected = await cmd.ExecuteNonQueryAsync();
  if (affected != distinct.Length) { await tx.RollbackAsync(); return Results.NotFound(...); }
  ```
  Один round-trip вместо N; какой именно id отсутствует, здесь не узнать — при необходимости добавьте `SELECT id FROM shipments WHERE id = ANY(@ids)` и сравните множества.
* Если требуется «повторное закрытие — ошибка», добавьте в `WHERE` условие `AND status <> 'closed'`; тогда `0` будет означать «нет такой доставки **или** уже закрыта». Это надо оговорить в контракте API.

**Проверка:**
```bash
curl -i -X POST localhost:8080/shipments/close-batch -H "Content-Type: application/json" -d '[1,2]'
curl -i -X POST localhost:8080/shipments/close-batch -H "Content-Type: application/json" -d '[1,999]' # 404, статусы не изменились
```

---

### Билет 7 — «Форум: посты и комментарии»

#### Задача 7.1 — `GET /posts/{id}/comment-count`

```csharp
app.MapGet("/posts/{id}/comment-count", async (int id) =>
{
    await using var conn = new NpgsqlConnection(cs);
    await conn.OpenAsync();

    // 1) существует ли пост?
    await using (var check = new NpgsqlCommand("SELECT COUNT(1) FROM posts WHERE id = @id", conn))
    {
        check.Parameters.AddWithValue("id", id);
        if ((long)(await check.ExecuteScalarAsync())! == 0)
            return Results.NotFound(new { error = $"Пост id={id} не найден" });
    }

    // 2) количество комментариев
    await using (var cnt = new NpgsqlCommand(
        "SELECT COUNT(*) FROM comments WHERE post_id = @id", conn))
    {
        cnt.Parameters.AddWithValue("id", id);
        long count = (long)(await cnt.ExecuteScalarAsync())!;
        return Results.Ok(new { postId = id, commentCount = count });
    }
});
```

**Почему так:**
* **Пост без комментариев** — валидная ситуация: `200 {"commentCount":0}`. **Отсутствующий пост** — `404`. Различить их можно только проверив `posts`: сам `COUNT(*) FROM comments` вернёт `0` в обоих случаях.
* `COUNT` → `bigint` → `long`.
* Один параметр `@id` в двух командах — тип и имя совпадают, инъекций нет.
* Вариант **в один запрос** (бонус):
  ```sql
  SELECT (SELECT COUNT(*) FROM comments c WHERE c.post_id = p.id)
  FROM posts p WHERE p.id = @id
  ```
  `ExecuteScalarAsync` вернёт `null`, если поста нет → сразу `404`, иначе `long`. Один round-trip, но по условию задачи ожидается именно `ExecuteScalarAsync` с проверкой — вариант выше «канонический».

#### Задача 7.2 — `DELETE /comments/{id}`

```csharp
app.MapDelete("/comments/{id}", async (int id) =>
{
    await using var conn = new NpgsqlConnection(cs);
    await conn.OpenAsync();

    await using var cmd = new NpgsqlCommand("DELETE FROM comments WHERE id = @id", conn);
    cmd.Parameters.AddWithValue("id", id);

    int affected = await cmd.ExecuteNonQueryAsync();
    return affected == 0
        ? Results.NotFound(new { error = $"Комментарий id={id} не найден" })
        : Results.Ok(new { deleted = affected, message = "Комментарий удалён" });
});
```

**Почему так:**
* `ExecuteNonQueryAsync` для `DELETE` возвращает число удалённых строк: `1` — успех, `0` — ничего не найдено → `404`. Отдельный `SELECT` не нужен (и был бы гонкой).
* По REST можно вернуть `204 NoContent` (`Results.NoContent()`), но тогда клиент не отличит «удалено» от «не найдено» без второго запроса; в учебной задаче осмысленнее `200` + `404`.
* Повторный `DELETE` того же id → `404`. Это не нарушение идемпотентности по эффекту (состояние то же), но код ответа честно сообщает, что удалять было нечего.
* Транзакция не нужна: один оператор в PostgreSQL атомарен сам по себе (неявная транзакция на оператор).

---

### Билет 8 — «Аптека: лекарства и продажи»

#### Задача 8.1 — `GET /sales/total?from=&to=`

```csharp
app.MapGet("/sales/total", async (DateTime? from, DateTime? to) =>
{
    if (from is null || to is null)
        return Results.BadRequest(new { error = "Укажите from и to, например ?from=2026-11-01&to=2026-12-01" });
    if (from > to)
        return Results.BadRequest(new { error = "from не может быть позже to" });

    // sales.at объявлен как TIMESTAMP (без таймзоны) -> Kind должен быть Unspecified
    DateTime fromValue = DateTime.SpecifyKind(from.Value, DateTimeKind.Unspecified);
    DateTime toValue   = DateTime.SpecifyKind(to.Value,   DateTimeKind.Unspecified);

    await using var conn = new NpgsqlConnection(cs);
    await conn.OpenAsync();

    await using var cmd = new NpgsqlCommand(@"
        SELECT COALESCE(SUM(s.qty * m.price), 0)
        FROM sales s
        JOIN meds m ON m.id = s.med_id
        WHERE s.at >= @from AND s.at < @to", conn);

    cmd.Parameters.Add("from", NpgsqlDbType.Timestamp).Value = fromValue;
    cmd.Parameters.Add("to",   NpgsqlDbType.Timestamp).Value = toValue;

    decimal total = (decimal)(await cmd.ExecuteScalarAsync())!;   // SUM(numeric) -> decimal
    return Results.Ok(new { from = fromValue, to = toValue, total });
});
```

**Про типы параметров (главное в этой задаче):**
* В C# — `DateTime`, в Npgsql — **явный** `NpgsqlDbType.Timestamp`, потому что колонка `at` объявлена как `TIMESTAMP` (`timestamp without time zone`).
* Npgsql 6+ строго следит за `DateTime.Kind`: `Kind=Utc` можно писать только в `timestamptz`; для `timestamp` нужен `Unspecified` (или `Local`). Отсюда `DateTime.SpecifyKind(...)` — иначе `ArgumentException`/`InvalidCastException` при записи. Если бы колонка была `timestamptz`, использовали бы `NpgsqlDbType.TimestampTz` и UTC-значения.
* Не передаём даты строками (`'2026-11-01'`): культура, формат и часовой пояс сервера начинают влиять на результат. Параметр передаёт бинарное значение — однозначно.
* `SUM(qty * price)`: `int * numeric` → `numeric` → `decimal`. (`SUM(int)` дал бы `bigint`/`long` — см. таблицу типов в части 3.)
* Интервал полуоткрытый `>= from AND < to`: не теряем продажи в последний день после полуночи и не дублируем границу при соседних периодах (`BETWEEN` включает обе границы).
* Пустой период → `COALESCE` → `0`, а не `DBNull`.

**Проверка:** `curl -s "localhost:8080/sales/total?from=2026-01-01&to=2027-01-01"`

#### Задача 8.2 — `POST /meds/restock` с логированием в `movements`

**Шаг 1. В схеме билета 8 нет таблицы движений — добавляем в `init.sql`:**

```sql
CREATE TABLE movements (
    id     SERIAL PRIMARY KEY,
    med_id INT NOT NULL REFERENCES meds(id),
    delta  INT NOT NULL,                 -- + приход, - расход
    at     TIMESTAMP NOT NULL DEFAULT NOW()
);
CREATE INDEX ix_movements_med ON movements(med_id, at DESC);
```

**Шаг 2. Эндпоинт:**

```csharp
app.MapPost("/meds/restock", async (RestockReq req) =>
{
    if (req.Delta <= 0)
        return Results.BadRequest(new { error = "Delta пополнения должна быть больше 0" });

    await using var conn = new NpgsqlConnection(cs);
    await conn.OpenAsync();
    await using var tx = await conn.BeginTransactionAsync();
    try
    {
        // 1) пополнение остатка
        await using var upd = new NpgsqlCommand(
            "UPDATE meds SET qty = qty + @delta WHERE id = @id", conn, tx);
        upd.Parameters.AddWithValue("delta", req.Delta);
        upd.Parameters.AddWithValue("id", req.MedId);

        int affected = await upd.ExecuteNonQueryAsync();
        if (affected == 0)
        {
            await tx.RollbackAsync();
            return Results.NotFound(new { error = $"Лекарство id={req.MedId} не найдено" });
        }

        // 2) журнал движения
        await using var log = new NpgsqlCommand(
            "INSERT INTO movements (med_id, delta) VALUES (@id, @delta)", conn, tx);
        log.Parameters.AddWithValue("id", req.MedId);
        log.Parameters.AddWithValue("delta", req.Delta);
        await log.ExecuteNonQueryAsync();

        await tx.CommitAsync();
        return Results.Ok(new { medId = req.MedId, added = req.Delta, message = "Остаток пополнен" });
    }
    catch
    {
        await tx.RollbackAsync();
        throw;
    }
});
```

```csharp
record RestockReq(int MedId, int Delta);
```

**Что должно произойти, если вторая команда не выполнится:**
* **Полный откат** обеих операций. Иначе остаток вырос, а записи в журнале нет → складская отчётность и инвентаризация не сойдутся, а восстановить «кто и когда» невозможно.
* Именно поэтому обе команды создаются с `tx`, а `Commit` вызывается **только** после успешного `INSERT`. Любое исключение → `catch` → `RollbackAsync`; `await using` гарантирует откат и при неожиданном выходе.
* `UPDATE ... WHERE id=@id` + проверка `affected == 0` даёт `404` для несуществующего лекарства и предотвращает «сироту» в `movements` (FK бы тоже не пустил, но мы не доводим до исключения).
* Полезное усиление схемы: `CHECK (delta <> 0)` в `movements` и `CHECK (qty >= 0)` в `meds`.

**Проверка:**
```bash
curl -i -X POST localhost:8080/meds/restock -H "Content-Type: application/json" -d '{"medId":1,"delta":50}'
docker compose exec db psql -U postgres -d shopdb -c "SELECT * FROM movements;"
```

---

### Билет 9 — «Университет: студенты и оценки»

#### Задача 9.1 — `GET /students/top?minAvg=` (через reader)

```csharp
app.MapGet("/students/top", async (decimal? minAvg) =>
{
    if (minAvg is null)
        return Results.BadRequest(new { error = "Укажите minAvg, например ?minAvg=4.5" });

    await using var conn = new NpgsqlConnection(cs);
    await conn.OpenAsync();

    await using var cmd = new NpgsqlCommand(@"
        SELECT s.id,
               s.name,
               ROUND(AVG(g.grade), 2) AS avg_grade,
               COUNT(g.id)            AS grades_count
        FROM students s
        JOIN grades g ON g.student_id = s.id
        GROUP BY s.id, s.name
        HAVING AVG(g.grade) >= @minAvg
        ORDER BY avg_grade DESC, s.name", conn);

    cmd.Parameters.Add("minAvg", NpgsqlDbType.Numeric).Value = minAvg.Value;

    await using var reader = await cmd.ExecuteReaderAsync();
    var list = new List<object>();
    while (await reader.ReadAsync())
        list.Add(new
        {
            id          = reader.GetInt32(0),
            name        = reader.GetString(1),
            avgGrade    = reader.GetDecimal(2),   // AVG(int) -> numeric -> decimal (!)
            gradesCount = reader.GetInt64(3)      // COUNT   -> bigint  -> long
        });

    return Results.Ok(new { minAvg = minAvg.Value, count = list.Count, students = list });
});
```

**Почему так:**
* Колонок несколько → `ExecuteReaderAsync`, а не `ExecuteScalarAsync` (он отдал бы только `s.id`).
* **`AVG(integer)` в PostgreSQL возвращает `numeric`**, а не `double` и не `int`. Поэтому `GetDecimal`, а параметр — `decimal`/`NpgsqlDbType.Numeric`. `reader.GetDouble(2)` бросит `InvalidCastException`.
* `HAVING`, а не `WHERE`: фильтр по результату агрегата применяется **после** группировки (`WHERE` не может содержать `AVG`). В `HAVING` пишем `AVG(g.grade)`, а не алиас `avg_grade` (алиас в `HAVING` недоступен; в `ORDER BY` — доступен).
* `JOIN` (inner) отсекает студентов без оценок — у них нет среднего балла; если нужны и такие, используйте `LEFT JOIN` и `COALESCE(AVG(...),0)`.
* В `ORDER BY avg_grade DESC` алиас использовать можно — PostgreSQL вычисляет его на этапе сортировки.

**Проверка:** `curl -s "localhost:8080/students/top?minAvg=4.5"`

#### Задача 9.2 — `DELETE /grades/{id}`

```csharp
app.MapDelete("/grades/{id}", async (int id) =>
{
    await using var conn = new NpgsqlConnection(cs);
    await conn.OpenAsync();

    await using var cmd = new NpgsqlCommand("DELETE FROM grades WHERE id = @id", conn);
    cmd.Parameters.AddWithValue("id", id);

    int affected = await cmd.ExecuteNonQueryAsync();
    if (affected == 0)
        return Results.NotFound(new { error = $"Оценка id={id} не найдена" });

    return Results.Ok(new { deleted = affected, message = "Оценка удалена" });
});
```

**Как число превращается в код ответа:** `DELETE` не бросает исключение, если строк нет; единственный сигнал — возвращённое `int`. `0 → 404`, `>0 → 200` (или `204`). Один оператор атомарен, транзакция не требуется; средний балл пересчитывается на лету, поэтому «синхронизировать» нечего.

---

### Билет 10 — «Ресторан: меню и заказы»

#### Задача 10.1 — `POST /menu/{id}/price` через `DataSet` / `DataAdapter`

Ключевая идея: цену меняем **не** SQL-`UPDATE` вручную, а правкой `DataRow` в памяти с последующим `DataAdapter.Update`, который сам сгенерирует/выполнит `UpdateCommand`.

```csharp
app.MapPost("/menu/{id}/price", (int id, decimal newPrice) =>
{
    if (newPrice < 0)
        return Results.BadRequest(new { error = "Цена не может быть отрицательной" });

    using var conn = new NpgsqlConnection(cs);

    // 1) SelectCommand с параметром -> Fill
    using var da = new NpgsqlDataAdapter("SELECT id, name, price FROM menu WHERE id = @id", conn);
    da.SelectCommand!.Parameters.AddWithValue("id", id);
    da.MissingSchemaAction = MissingSchemaAction.AddWithKey;   // подтянуть PK

    var ds = new DataSet("restaurant");
    da.Fill(ds, "menu");
    var dt = ds.Tables["menu"]!;

    // 2) нашли строку в DataTable
    if (dt.Rows.Count == 0)
        return Results.NotFound(new { error = $"Блюдо id={id} не найдено" });

    DataRow row = dt.Rows[0];
    decimal oldPrice = row.Field<decimal>("price");

    // 3) изменили значение колонки -> RowState станет Modified
    row["price"] = newPrice;

    // 4) настроили UpdateCommand: параметры привязаны к КОЛОНКАМ DataTable
    var update = new NpgsqlCommand("UPDATE menu SET price = @price WHERE id = @id", conn);
    update.Parameters.Add(new NpgsqlParameter("@price", NpgsqlDbType.Numeric)
    {
        SourceColumn  = "price",
        SourceVersion = DataRowVersion.Current      // новое значение
    });
    update.Parameters.Add(new NpgsqlParameter("@id", NpgsqlDbType.Integer)
    {
        SourceColumn  = "id",
        SourceVersion = DataRowVersion.Original     // ключ как он был прочитан
    });
    da.UpdateCommand = update;

    // 5) Update сам откроет соединение, выполнит UPDATE для Modified-строк и закроет соединение
    int affected = da.Update(dt);                   // после успеха RowState -> Unchanged

    return Results.Ok(new
    {
        id,
        oldPrice,
        newPrice,
        affectedRows = affected,
        rowState = row.RowState.ToString(),
        message = "Цена обновлена через DataAdapter"
    });
});
```

**Разбор цепочки из подсказки:**
1. **`Fill`** — `DataAdapter` открывает соединение (если закрыто), выполняет `SelectCommand`, наполняет `DataTable`, закрывает соединение. Данные теперь «отсоединены».
2. **Поиск строки** — здесь строка одна (`WHERE id=@id`); в общем случае `dt.Rows.Find(id)` (требует `PrimaryKey`, поэтому `AddWithKey`) или `dt.Select($"id = {id}")`.
3. **Изменение колонки** — `row["price"] = newPrice` переводит строку в `RowState.Modified`; `DataAdapter` позже посмотрит именно на состояния строк.
4. **`UpdateCommand`** — команда с параметрами, у которых заданы `SourceColumn` (из какой колонки брать значение) и `SourceVersion` (`Current` — новое, `Original` — прочитанное). Для ключа берём `Original`, чтобы найти нужную строку даже если ключ менялся. Альтернатива ручной настройке — `new NpgsqlCommandBuilder(da)`, который сгенерирует `Insert/Update/Delete` автоматически (требует PK в `DataTable`).
5. **`Update(dt)`** — обходит изменённые строки, выполняет нужную команду для каждой, возвращает число обработанных строк и сбрасывает `RowState` в `Unchanged`.

**Тонкости:**
* Если не задать `UpdateCommand` (и не использовать `CommandBuilder`), `Update` бросит InvalidOperationException либо «проглотит» изменения — цена в БД не поменяется, хотя в памяти поменялась.
* Без PK/`AddWithKey` автогенерация команд невозможна.
* `da.Update` — синхронный API: в .NET 8 у `DataAdapter` нет `UpdateAsync`. Это нормально для учебной задачи; в высоконагруженном коде такой эндпоинт лучше делать на `ExecuteNonQueryAsync`.
* Оптимистичная блокировка «из коробки»: если добавить в `WHERE` условие `AND price = @oldPrice` с `SourceVersion=Original`, `affected=0` будет означать конфликт конкурентного изменения (`409`).

**Проверка:** `curl -i -X POST "localhost:8080/menu/1/price?newPrice=350"`

#### Задача 10.2 — `GET /orders/total`

```csharp
app.MapGet("/orders/total", async () =>
{
    await using var conn = new NpgsqlConnection(cs);
    await conn.OpenAsync();

    await using var cmd = new NpgsqlCommand(@"
        SELECT COALESCE(SUM(o.qty * m.price), 0)
        FROM orders o
        JOIN menu m ON m.id = o.menu_id", conn);

    object? raw = await cmd.ExecuteScalarAsync();
    decimal total = Convert.ToDecimal(raw);      // SUM(numeric) -> decimal

    return Results.Ok(new { total, currency = "RUB" });
});
```

**Какого типа будет число (вопрос подсказки):**
* `o.qty` — `integer`, `m.price` — `numeric(10,2)`; произведение `int * numeric` → **`numeric`**; `SUM(numeric)` → **`numeric`** → в .NET **`decimal`**. Прямое приведение `(decimal)raw` работает.
* Для сравнения: `SUM(integer)` → `bigint` (`long`), `COUNT(*)` → `bigint` (`long`), `AVG(integer)` → `numeric` (`decimal`), `SUM(double precision)` → `double`.
* `COALESCE(..., 0)` обязателен: при отсутствии заказов `SUM` вернёт `NULL` → `DBNull`, и `(decimal)DBNull.Value` бросит исключение. `Convert.ToDecimal` перестраховывает от смены типа, но `DBNull` он тоже не примет — поэтому именно `COALESCE` в SQL.
* Выручка считается по **текущей** цене меню. В реальном ресторане цену фиксируют в момент заказа (`orders.price`), иначе после изменения меню «поедет» вся история выручки — хорошее замечание на защите.

**Проверка:** `curl -s localhost:8080/orders/total`

---

### Билет 11 — «Авиакомпания: рейсы и брони»

#### Задача 11.1 — `GET /flights/{id}/free`

```csharp
app.MapGet("/flights/{id}/free", async (int id) =>
{
    await using var conn = new NpgsqlConnection(cs);
    await conn.OpenAsync();

    // вычитание делаем В SQL
    await using var cmd = new NpgsqlCommand(
        "SELECT seats_total - seats_taken FROM flights WHERE id = @id", conn);
    cmd.Parameters.AddWithValue("id", id);

    object? raw = await cmd.ExecuteScalarAsync();
    if (raw is null)
        return Results.NotFound(new { error = $"Рейс id={id} не найден" });

    return Results.Ok(new { flightId = id, freeSeats = Convert.ToInt32(raw) });
});
```

**Где уместнее вычислять и почему — в SQL:**
* **Один столбец и один round-trip** вместо чтения двух колонок и вычитания в C#; меньше трафика и кода.
* **Консистентность:** оба значения берутся из одного снапшота одного оператора. Если читать `seats_total` и `seats_taken` двумя запросами, между ними может пройти бронирование, и результат окажется бессмысленным.
* `NULL` от `ExecuteScalar` здесь однозначно означает «рейс не найден» (сами колонки `NOT NULL`) — elegantly решает и `404`.
* `int - int` → `integer` → `int`; `Convert.ToInt32` страхует от смены типа.
* В C# вычитание было бы уместно, если бы значение уже находилось в памяти (например, в `DataTable`-отчёте `/flights/dataset`) — тогда повторный поход в БД не нужен.

#### Задача 11.2 — `DELETE /bookings/{id}` (освободить место атомарно)

```csharp
app.MapDelete("/bookings/{id}", async (int id) =>
{
    await using var conn = new NpgsqlConnection(cs);
    await conn.OpenAsync();
    await using var tx = await conn.BeginTransactionAsync();
    try
    {
        // 1) узнаём рейс и блокируем строку брони от параллельной отмены
        await using var get = new NpgsqlCommand(
            "SELECT flight_id FROM bookings WHERE id = @id FOR UPDATE", conn, tx);
        get.Parameters.AddWithValue("id", id);

        object? raw = await get.ExecuteScalarAsync();
        if (raw is null)
        {
            await tx.RollbackAsync();
            return Results.NotFound(new { error = $"Бронь id={id} не найдена" });
        }
        int flightId = (int)raw;

        // 2) удаляем бронь (дочерняя таблица)
        await using var del = new NpgsqlCommand("DELETE FROM bookings WHERE id = @id", conn, tx);
        del.Parameters.AddWithValue("id", id);
        int deleted = await del.ExecuteNonQueryAsync();
        if (deleted == 0)
        {
            await tx.RollbackAsync();
            return Results.NotFound(new { error = "Бронь уже отменена" });
        }

        // 3) освобождаем место (родительская таблица), не уходя ниже нуля
        await using var upd = new NpgsqlCommand(
            "UPDATE flights SET seats_taken = GREATEST(seats_taken - 1, 0) WHERE id = @id", conn, tx);
        upd.Parameters.AddWithValue("id", flightId);
        await upd.ExecuteNonQueryAsync();

        await tx.CommitAsync();
        return Results.Ok(new { bookingId = id, flightId, message = "Бронь отменена, место освобождено" });
    }
    catch
    {
        await tx.RollbackAsync();
        throw;
    }
});
```

**Почему транзакция обязательна:**
* Без неё возможны два «полу-состояния»: бронь удалена, а `seats_taken` не уменьшен (место «сгорело», рейс недоберёт пассажиров), либо `seats_taken` уменьшен, а бронь осталась (овербукинг — продано больше мест, чем есть).
* `BeginTransactionAsync` + `Commit` только после обеих команд + `Rollback` в `catch` дают атомарность; `await using` страхует откат при любом выходе.
* `FOR UPDATE` на строке брони + проверка `deleted == 0` исключают **двойную отмену** одним и тем же id (иначе `seats_taken` уменьшился бы дважды).
* Порядок «дочерняя → родительская» безопасен по FK; `GREATEST(...,0)` — защита от отрицательного счётчика при рассинхроне данных.
* Полезное усиление схемы: `CHECK (seats_taken >= 0 AND seats_taken <= seats_total)`.
* Архитектурная альтернатива: не хранить `seats_taken`, а считать `COUNT(bookings)` — тогда отмена = один `DELETE`, и транзакция не нужна (как в билете 14). Счётчик — осознанная денормализация ради скорости, и платой за неё становится необходимость транзакций.

---

### Билет 12 — «Кинотеатр: сеансы и билеты»

#### Задача 12.1 — `GET /sessions/{id}/free` одним запросом

```csharp
app.MapGet("/sessions/{id}/free", async (int id) =>
{
    await using var conn = new NpgsqlConnection(cs);
    await conn.OpenAsync();

    // seats - COUNT(tickets) за ОДНО обращение к БД (коррелированный подзапрос)
    await using var cmd = new NpgsqlCommand(@"
        SELECT s.seats - (SELECT COUNT(*) FROM tickets t WHERE t.session_id = s.id)
        FROM sessions s
        WHERE s.id = @id", conn);
    cmd.Parameters.AddWithValue("id", id);

    object? raw = await cmd.ExecuteScalarAsync();
    if (raw is null)
        return Results.NotFound(new { error = $"Сеанс id={id} не найден" });

    long free = Convert.ToInt64(raw);   // int - bigint = bigint -> long (!)
    return Results.Ok(new { sessionId = id, freeSeats = free });
});
```

**Какой запрос считает это одним обращением и почему так:**
* **Коррелированный подзапрос** в списке выборки: `s.seats - (SELECT COUNT(*) ...)`. Читается одна строка `sessions`, `COUNT` считается по индексу/фильтру `tickets.session_id`.
* Почему не `LEFT JOIN ... GROUP BY`: вариант `SELECT s.seats - COUNT(t.id) FROM sessions s LEFT JOIN tickets t ON ... WHERE s.id=@id GROUP BY s.seats` тоже даёт одну строку и корректен (при отсутствии билетов `COUNT(t.id)=0`), но при «нет такого сеанса» вернёт **пустой результат** — тоже `404`. Подзапрос короче и не требует `GROUP BY`.
* **Ловушка типов:** `COUNT(*)` → `bigint`, поэтому `integer - bigint` = `bigint` → в .NET `long`. `(int)raw` бросит `InvalidCastException`; используйте `Convert.ToInt64`/`GetInt64`.
* Альтернатива «в C#»: два запроса (`seats`, затем `COUNT`) — лишний round-trip и риск несогласованности при параллельной продаже билетов. Считаем в БД.
* Индекс `CREATE INDEX ON tickets(session_id);` ускоряет `COUNT`.

#### Задача 12.2 — `POST /sessions` с валидацией `seats > 0`

```csharp
app.MapPost("/sessions", async (CreateSessionReq req) =>
{
    // валидация ДО обращения к БД
    if (string.IsNullOrWhiteSpace(req.Title))
        return Results.BadRequest(new { error = "Title обязателен" });
    if (req.Seats <= 0)
        return Results.BadRequest(new { error = "Количество мест должно быть больше 0" });

    await using var conn = new NpgsqlConnection(cs);
    await conn.OpenAsync();

    await using var cmd = new NpgsqlCommand(@"
        INSERT INTO sessions (title, seats)
        VALUES (@title, @seats)
        RETURNING id", conn);
    cmd.Parameters.AddWithValue("title", req.Title.Trim());
    cmd.Parameters.AddWithValue("seats", req.Seats);

    int newId = (int)(await cmd.ExecuteScalarAsync())!;   // RETURNING id -> integer
    return Results.Created($"/sessions/{newId}", new { id = newId, title = req.Title, seats = req.Seats });
});
```

```csharp
record CreateSessionReq(string Title, int Seats);
```

**Почему так:**
* `seats <= 0` — проверка входных данных, для неё БД не нужна: отсекаем запрос до аренды соединения из пула.
* `INSERT ... RETURNING id` + `ExecuteScalarAsync` — один запрос вместо «`INSERT` + `SELECT currval/max(id)`». `ExecuteNonQueryAsync` id не вернёт, а `SELECT MAX(id)` в конкурентной среде вернёт чужую строку.
* `SERIAL` выдаёт id из последовательности; `RETURNING` отдаёт именно **наш** id, безопасен при параллельных вставках.
* Ответ `201 Created` + `Location` — корректный REST.
* Дублирующая защита в схеме: `ALTER TABLE sessions ADD CONSTRAINT seats_positive CHECK (seats > 0);`

**Проверка:**
```bash
curl -i -X POST localhost:8080/sessions -H "Content-Type: application/json" -d '{"title":"Фильм В","seats":40}'
curl -i -X POST localhost:8080/sessions -H "Content-Type: application/json" -d '{"title":"Плохой","seats":0}' # 400
```

---

### Билет 13 — «Почта: посылки и трекинг»

#### Задача 13.1 — `GET /packages/by-status?status=`

```csharp
app.MapGet("/packages/by-status", async (string? status) =>
{
    if (string.IsNullOrWhiteSpace(status))
        return Results.BadRequest(new { error = "Параметр status обязателен, например ?status=new" });

    await using var conn = new NpgsqlConnection(cs);
    await conn.OpenAsync();

    await using var cmd = new NpgsqlCommand(
        "SELECT id, code, status FROM packages WHERE status = @status ORDER BY id", conn);
    cmd.Parameters.AddWithValue("status", status.Trim());

    await using var reader = await cmd.ExecuteReaderAsync();
    var list = new List<object>();
    while (await reader.ReadAsync())
        list.Add(new
        {
            id     = reader.GetInt32(0),
            code   = reader.GetString(1),
            status = reader.GetString(2)
        });

    return Results.Ok(new { status, count = list.Count, items = list });
});
```

**Почему так:**
* Нет параметра → **400** (по условию), а не «вернуть всё»: молчаливая подмена контракта опасна (клиент думает, что отфильтровал).
* Значение статуса — только параметр `@status`. Конкатенация `"... WHERE status='" + status + "'"` дала бы инъекцию (`' OR '1'='1`).
* Несколько колонок → `ExecuteReaderAsync`; `while (await reader.ReadAsync())` — асинхронное чтение без блокировки потока.
* Пустой результат — `200` с `count: 0`.

#### Задача 13.2 — расширенный `POST /packages/status` (проверка справочника `statuses` до `UPDATE`)

```csharp
app.MapPost("/packages/status", async (StatusReq s) =>
{
    // (0) валидация без БД
    if (string.IsNullOrWhiteSpace(s.Status))
        return Results.BadRequest(new { error = "Status обязателен" });

    await using var conn = new NpgsqlConnection(cs);
    await conn.OpenAsync();
    await using var tx = await conn.BeginTransactionAsync();   // требование билета: смена статуса в транзакции
    try
    {
        // (1) новый статус существует в справочнике?
        await using (var check = new NpgsqlCommand(
            "SELECT COUNT(*) FROM statuses WHERE name = @status", conn, tx))
        {
            check.Parameters.AddWithValue("status", s.Status);
            long exists = (long)(await check.ExecuteScalarAsync())!;
            if (exists == 0)
            {
                await tx.RollbackAsync();
                return Results.BadRequest(new { error = $"Недопустимый статус '{s.Status}'" });
            }
        }

        // (2) только теперь UPDATE
        await using var upd = new NpgsqlCommand(
            "UPDATE packages SET status = @status WHERE id = @id", conn, tx);
        upd.Parameters.AddWithValue("status", s.Status);
        upd.Parameters.AddWithValue("id", s.PackageId);

        int affected = await upd.ExecuteNonQueryAsync();
        if (affected == 0)
        {
            await tx.RollbackAsync();
            return Results.NotFound(new { error = $"Посылка id={s.PackageId} не найдена" });
        }

        await tx.CommitAsync();
        return Results.Ok(new { packageId = s.PackageId, status = s.Status, affectedRows = affected });
    }
    catch
    {
        await tx.RollbackAsync();
        throw;
    }
});
```

**Порядок и коды ответов:**
1. Пустой `Status` → `400` (без БД).
2. `SELECT COUNT(*) FROM statuses WHERE name=@status` через `ExecuteScalarAsync` → `0` → **400 Bad Request**: значение не из справочника, это ошибка валидации, а не отсутствие ресурса.
3. `UPDATE ... WHERE id=@id` через `ExecuteNonQueryAsync` → `0` → **404 Not Found**: статус допустим, но посылки нет.
4. Всё успешно → `Commit` → `200`.

**Замечания:**
* Разные коды для двух видов отказа (`400` vs `404`) — это осмысленный контракт: клиент понимает, что именно исправлять.
* Проверка справочника до `UPDATE` не даёт записать «мусорный» статус и не полагается на исключение как на способ валидации.
* В схеме билета `packages.status` — просто `VARCHAR`, FK на `statuses(name)` нет. Правильное усиление: `ALTER TABLE packages ADD CONSTRAINT fk_status FOREIGN KEY (status) REFERENCES statuses(name);` (потребует `UNIQUE` на `statuses.name`). Тогда БД станет последним гарантом, а проверка в коде останется ради дружелюбных сообщений.
* Транзакция здесь и по условию билета, и по смыслу: проверка справочника и обновление должны относиться к одному снапшоту данных.

---

### Билет 14 — «Онлайн-курсы: студенты и уроки»

#### Задача 14.1 — `GET /courses/{id}/free`

```csharp
app.MapGet("/courses/{id}/free", async (int id) =>
{
    await using var conn = new NpgsqlConnection(cs);
    await conn.OpenAsync();

    await using var cmd = new NpgsqlCommand(@"
        SELECT c.seats - (SELECT COUNT(*) FROM enrollments e WHERE e.course_id = c.id)
        FROM courses c
        WHERE c.id = @id", conn);
    cmd.Parameters.AddWithValue("id", id);

    object? raw = await cmd.ExecuteScalarAsync();
    if (raw is null)
        return Results.NotFound(new { error = $"Курс id={id} не найден" });

    long free = Convert.ToInt64(raw);      // int - bigint -> bigint
    return Results.Ok(new { courseId = id, freeSeats = free });
});
```

**Почему одним запросом без `JOIN` в C#:**
* «`JOIN` в C#» означал бы: вытянуть курс, вытянуть все записи, посчитать в памяти. Это два запроса, лишний трафик и несогласованность при конкурентной записи.
* Коррелированный подзапрос `(SELECT COUNT(*) ...)` считает всё на сервере в одном снапшоте; наружуcomes одно число.
* `COUNT(*)` → `bigint`, поэтому результат вычитания — `long`, а не `int`.
* Для скорости: `CREATE INDEX ON enrollments(course_id);`
* Заметьте: свободные места здесь **вычисляемые**, а не хранимый счётчик — это делает задачу 14.2 тривиальной.

#### Задача 14.2 — `DELETE /enrollments/{id}` (+ почему транзакция не нужна)

```csharp
app.MapDelete("/enrollments/{id}", async (int id) =>
{
    await using var conn = new NpgsqlConnection(cs);
    await conn.OpenAsync();

    await using var cmd = new NpgsqlCommand("DELETE FROM enrollments WHERE id = @id", conn);
    cmd.Parameters.AddWithValue("id", id);

    int affected = await cmd.ExecuteNonQueryAsync();
    if (affected == 0)
        return Results.NotFound(new { error = $"Запись id={id} не найдена" });

    return Results.Ok(new { deleted = affected, message = "Запись удалена, место освободилось автоматически" });
});
```

**Объяснение «почему транзакция не обязательна» (это требуется по условию):**
1. **Один оператор = одна неявная транзакция.** PostgreSQL выполняет каждый оператор атомарно: `DELETE` либо удалит строку, либо не удалит ничего. Промежуточных состояний, которые нужно склеивать, нет.
2. **Нет денормализованного счётчика.** Свободные места в билете 14 не хранятся (`courses.seats` — вместимость, а занятость = `COUNT(enrollments)`). Удалив запись, мы автоматически освобождаем место: вторая команда не нужна, а значит нечего объединять транзакцией.
3. **Нет каскадных изменений в других таблицах**, которые должны быть согласованы с удалением.
4. Сравните с билетом 11: там есть `flights.seats_taken`, который надо уменьшать **вместе** с удалением брони — вот там транзакция обязательна. Разница именно в наличии второго изменяемого объекта.
5. Оговорка: если бы удаление сопровождалось, например, записью в журнал отчислений или пересчётом статистики, транзакция снова стала бы необходимой.

---

### Билет 15 — «Комплексный: заказы и склад»

#### Задача 15.1 — `GET /orders/by-product?productId=` через Dapper

```csharp
app.MapGet("/orders/by-product", async (int? productId) =>
{
    if (productId is null)
        return Results.BadRequest(new { error = "Укажите productId, например ?productId=1" });

    await using var conn = new NpgsqlConnection(cs);

    const string sql = @"
        SELECT id,
               product_id  AS ProductId,
               quantity,
               created_at  AS CreatedAt
        FROM orders
        WHERE product_id = @productId
        ORDER BY created_at DESC, id DESC";

    // анонимный объект параметров: имя свойства productId == имя @productId
    var orders = await conn.QueryAsync<OrderDto>(sql, new { productId = productId.Value });

    return Results.Ok(new { productId = productId.Value, count = orders.Count(), items = orders });
});
```

```csharp
// в конец Program.cs
class OrderDto
{
    public int Id { get; set; }
    public int? ProductId { get; set; }        // в схеме билета product_id без NOT NULL
    public int? Quantity { get; set; }
    public DateTime CreatedAt { get; set; }
}
```

**Про имена параметров (главная ловушка из подсказки):**
* Dapper строит параметры **из имён свойств анонимного объекта**. `new { productId }` даёт параметр `productId`, который совпадает с `@productId` в SQL. **Регистр не важен** (`productId` ≈ `@ProductId`), а **имя — важно**: `new { id = productId }` даст параметр `id`, и Npgsql/Dapper сообщит, что параметр `@productId` не задан (либо запрос уйдёт с unexpected параметром).
* Синтаксис `new { productId }` (projection initializer) берёт имя переменной — удобно и не даёт опечаток.
* Никакой конкатенации значений в SQL: Dapper превращает объект в реальные `NpgsqlParameter`.
* Алиасы `AS ProductId`, `AS CreatedAt` избавляют от зависимости из `DefaultTypeMap.MatchNamesWithUnderscores`; если глобальная настройка включена (как в билете 5), алиасы не нужны.
* Если DTO не хочется — `conn.QueryAsync(sql, new { productId })` вернёт `dynamic`, что тоже полностью решает задачу.
* `count` считаем в C# по уже полученной коллекции; отдельный `COUNT`-запрос здесь не нужен.

**Проверка:** `curl -s "localhost:8080/orders/by-product?productId=1"`

#### Задача 15.2 — `GET /inventory/low?threshold=` через `DataSet` / `DataAdapter` / `DataTable`

```csharp
app.MapGet("/inventory/low", (int? threshold) =>
{
    if (threshold is null)
        return Results.BadRequest(new { error = "Укажите параметр threshold (целое число)" });

    using var conn = new NpgsqlConnection(cs);
    using var da = new NpgsqlDataAdapter("SELECT product_id, stock FROM inventory", conn);
    da.MissingSchemaAction = MissingSchemaAction.AddWithKey;

    var ds = new DataSet("warehouse");
    da.Fill(ds, "inventory");                 // соединение открывается/закрывается внутри Fill
    var dt = ds.Tables["inventory"]!;

    // DataTable.Select НЕ параметризуется.
    // Безопасно, потому что threshold — int: тип уже разобран модель-биндером,
    // в строку фильтра физически не может попасть текст/кавычки/оператор.
    string literal = threshold.Value.ToString(CultureInfo.InvariantCulture);
    DataRow[] found = dt.Select($"stock < {literal}", "stock ASC");

    var items = found.Select(r => new
    {
        productId = r.Field<int>("product_id"),
        stock     = r.Field<int>("stock")
    }).ToList();

    return Results.Ok(new
    {
        threshold   = threshold.Value,
        totalRows   = dt.Rows.Count,
        lowCount    = items.Count,
        minStock    = dt.Rows.Count == 0 ? null : dt.Compute("MIN(stock)", ""),
        filter      = $"stock < {literal}",
        items
    });
});
```

**Как безопасно вставить значение в непараметризуемый `Select` (ответ на подсказку):**
* Язык выражений `DataTable.Select` — **не SQL** и параметров не поддерживает вообще. Единственная защита — **типизация и валидация**: `int? threshold` разбирается ASP.NET Core до входа в обработчик. Если в query придёт `?threshold=1 OR 1=1`, привязка не сработает и вернётся `400` ещё до нашего кода. В строку фильтра попадает только числовой литерал.
* `ToString(CultureInfo.InvariantCulture)` — чтобы разделители/знак не зависели от культуры сервера (для `int` критично в exotic-культурах, для `decimal` — обязательно).
* **Так нельзя делать со строками**: `dt.Select($"name = '{name}'")` — прямая инъекция в язык фильтров (кавычка, `OR`, `LIKE`). Для строк либо фильтруйте в SQL параметром, либо используйте LINQ to DataSet: `dt.AsEnumerable().Where(r => r.Field<string>("name") == name)` — сравнение значений, а не разбор выражения.
* Более правильный «промышленный» вариант — фильтр в SQL (`WHERE stock < @threshold`) и `da.SelectCommand.Parameters`: тогда в память не тянется вся таблица. Вариант с `Fill` + `Select` показан потому, что его требует задание (демонстрация отсоединённой модели).
* `dt.Compute("MIN(stock)", "")` — агрегат по `DataTable` без обращения к БД; для пустой таблицы вернёт `DBNull`, поэтому проверка `Rows.Count`.

**Проверка:** `curl -s "localhost:8080/inventory/low?threshold=60"`; `?threshold=abc` → `400`.

---

## Часть 3. Справочники и типовые ошибки

### 3.1 Какой `Execute*` выбирать

| Метод | Что возвращает | Когда применять | Примеры задач |
|---|---|---|---|
| `ExecuteScalarAsync` | `object?` — **первая колонка первой строки** | одно значение: `COUNT`, `SUM`, `EXISTS`, `INSERT ... RETURNING id` | 5.2, 6.1, 7.1, 10.2, 11.1, 12.1, 12.2, 14.1 |
| `ExecuteReaderAsync` | `DbDataReader` — поток строк, несколько колонок | списки, отчёты, «две колонки одним запросом» | 1.1, 3.1, 9.1, 13.1 |
| `ExecuteNonQueryAsync` | `int` — число затронутых строк | `INSERT`/`UPDATE`/`DELETE`; `0` → `404` | 1.2, 6.2, 7.2, 9.2, 14.2 |
| `DataAdapter.Fill` / `Update` | заполнение / число обработанных строк | отсоединённая модель `DataSet`/`DataTable` | 10.1, 15.2, билет 5 `/employees/table` |
| Dapper `QueryAsync` / `ExecuteAsync` / `ExecuteScalarAsync` | объекты / `int` / скаляр | краткий маппинг и параметры из анонимного объекта | 4.2, 5.1, 15.1 |

### 3.2 Соответствие типов PostgreSQL → .NET (частая причина `InvalidCastException`)

| PostgreSQL | .NET | Комментарий |
|---|---|---|
| `integer` (`SERIAL`) | `int` | `GetInt32` |
| `bigint` | `long` | `GetInt64` |
| `numeric` / `decimal` | `decimal` | деньги, `GetDecimal` |
| `double precision` | `double` | не для денег |
| `text` / `varchar` | `string` | `GetString` |
| `timestamp` | `DateTime` (`Kind=Unspecified`) | `NpgsqlDbType.Timestamp` |
| `timestamptz` | `DateTime` (`Kind=Utc`) | `NpgsqlDbType.TimestampTz` |
| **`COUNT(*)`** | **`long`** | не `int`! |
| **`SUM(numeric)`** | **`decimal`** | |
| `SUM(integer)` | `long` | |
| **`AVG(integer)`** | **`decimal`** | не `double`! |
| `integer - bigint` | `long` | задачи 12.1, 14.1 |
| `NULL` / пустой агрегат | `DBNull.Value` | лечится `COALESCE` в SQL |

### 3.3 Транзакции и конкурентность

* Все команды внутри транзакции создаются как `new NpgsqlCommand(sql, conn, tx)` — забытый `tx` это классическая ошибка.
* `Commit` только после успеха всех команд; `Rollback` в `catch`; `await using` — дополнительная страховка (без `Commit` транзакция откатывается при `Dispose`).
* «Прочитал → проверил → изменил» требует `SELECT ... FOR UPDATE` (задачи 3.2, 4.1, 11.2) либо одного атомарного `UPDATE ... WHERE условие`.
* Блокируйте строки в **детерминированном порядке** (например, `ORDER BY id`), иначе получите deadlock `40P01` при встречных переводах.
* Один оператор атомарен сам по себе — транзакция для одиночного `DELETE` не нужна (7.2, 9.2, 14.2).

### 3.4 Коды ошибок PostgreSQL, которые стоит знать

| SqlState | Значение | Как реагировать в API |
|---|---|---|
| `23503` | foreign_key_violation | `404`/`400` («ссылка не существует») |
| `23505` | unique_violation | `409 Conflict` |
| `23502` | not_null_violation | `400` |
| `23514` | check_violation | `400`/`409` («остаток не может быть отрицательным») |
| `40P01` | deadlock_detected | повторить транзакцию (retry) |
| `40001` | serialization_failure | повторить транзакцию |
| `53300` | too_many_connections | пул исчерпан / лимит сервера |

### 3.5 Грабли, на которые наступают чаще всего

1. `(int)await cmd.ExecuteScalarAsync()` для `COUNT(*)` → `InvalidCastException` (там `long`).
2. Забытый `COALESCE` для `SUM`/`AVG` на пустой выборке → `DBNull` → исключение при приведении.
3 . Одно соединение на два параллельных запроса → `NpgsqlOperationInProgressException`. Нужны два соединения (билет 5).
4. Забытый `Dispose`/`await using` → исчерпание пула (`Maximum Pool Size=20`).
5. Конкатенация значений в SQL → SQL-инъекция. Параметры — всегда.
6. `DataTable.Select` со строковым значением из запроса → инъекция в язык фильтров (15.2).
7. `DataAdapter.Update` без `UpdateCommand`/`CommandBuilder` или без PK → изменения в памяти не доезжают до БД (10.1).
8. `DateTime` c `Kind=Utc` в колонку `timestamp` → исключение Npgsql (8.1).
9. Валидация, требующая БД, вне транзакции/блокировки → гонка «check-then-act».
10. Правка `init.sql` без `docker compose down -v` → скрипт не выполняется, кажется, что «код не работает».
11. Объявление `record` **до** `app.Run()` в top-level statements → ошибка компиляции: типы должны идти после операторов.
12. Возврат `DataTable` напрямую в `Results.Ok` → нечитаемый JSON; проецируйте в анонимный тип/DTO.

---

## Часть 4. Итоговый чек-лист

**Билет №5:**
- [x] `GET /parallel` — два соединения, `Task.WhenAll`, `Stopwatch`, пул (+ прогрев и сравнение с последовательным выполнением)
- [x] `POST /raise` — `BeginTransactionAsync`, параметры, `ExecuteNonQueryAsync`, `Commit`/`Rollback`, `404` для отдела
- [x] `GET /employees` — Dapper `QueryAsync<T>`, маппинг `snake_case`
- [x] `GET /employees/table` — `DataSet` + `DataAdapter` + `DataTable`, `Select`, `Compute`, PK
- [x] Асинхронность везде (`OpenAsync`, `Execute*Async`, `ReadAsync`), освобождение через `await using`
- [x] Доп. 5.1 `GET /departments/stats` — `LEFT JOIN` + `GROUP BY` + `COUNT(e.id)` + `COALESCE(AVG(...))`
- [x] Доп. 5.2 `POST /employees` — валидация → `SELECT COUNT(1)` → `INSERT ... RETURNING id` → `201`

**Дополнительные задачи (30 шт.):**
- [x] 1.1 stats через reader · 1.2 `404` по `ExecuteNonQuery`
- [x] 2.1 таблица `transfers` + история · 2.2 запрет self-transfer до транзакции
- [x] 3.1 low + `400` без параметра · 3.2 consume с `FOR UPDATE`
- [x] 4.1 return в транзакции · 4.2 available через Dapper (+ разбор анонимного типа)
- [x] 5.1 stats по отделам · 5.2 создание сотрудника
- [x] 6.1 count двумя командами · 6.2 close-batch с откатом при `affected == 0`
- [x] 7.1 comment-count + `404` для поста · 7.2 delete комментария
- [x] 8.1 total с `NpgsqlDbType.Timestamp` · 8.2 restock + `movements` в транзакции
- [x] 9.1 top через reader (`HAVING`, `decimal`) · 9.2 delete оценки
- [x] 10.1 цена через `Fill → DataRow → UpdateCommand → Update` · 10.2 выручка (`decimal`)
- [x] 11.1 free в SQL · 11.2 отмена брони атомарно
- [x] 12.1 free одним запросом (`long`!) · 12.2 создание сеанса с валидацией
- [x] 13.1 by-status + `400` · 13.2 проверка `statuses` до `UPDATE`
- [x] 14.1 free подзапросом · 14.2 delete + объяснение отсутствия транзакции
- [x] 15.1 Dapper с анонимными параметрами · 15.2 `DataTable.Select` и безопасность `int`
