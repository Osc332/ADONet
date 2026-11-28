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
// Билет 5, задача 1: GET /parallel
// ============================================================
app.MapGet("/parallel", async () =>
{
    // прогрев пула
    await using (var warm = new NpgsqlConnection(cs))
        await warm.OpenAsync();

    static async Task<long> CountAsync(string cs, string sql)
    {
        await using var conn = new NpgsqlConnection(cs);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(sql, conn);
        return (long)(await cmd.ExecuteScalarAsync())!;
    }

    var swSeq = Stopwatch.StartNew();
    long empSeq = await CountAsync(cs, "SELECT COUNT(*) FROM employees");
    long depSeq = await CountAsync(cs, "SELECT COUNT(*) FROM departments");
    swSeq.Stop();

    var swPar = Stopwatch.StartNew();
    Task<long> tEmp = CountAsync(cs, "SELECT COUNT(*) FROM employees");
    Task<long> tDep = CountAsync(cs, "SELECT COUNT(*) FROM departments");
    await Task.WhenAll(tEmp, tDep);
    swPar.Stop();

    return Results.Ok(new
    {
        employees    = tEmp.Result,
        departments  = tDep.Result,
        sequentialMs = swSeq.ElapsedMilliseconds,
        parallelMs   = swPar.ElapsedMilliseconds
    });
});

// ============================================================
// Билет 5, задача 2: POST /raise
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
        await using var check = new NpgsqlCommand(
            "SELECT COUNT(1) FROM departments WHERE id = @id", conn, tx);
        check.Parameters.AddWithValue("id", r.DepId);
        long exists = (long)(await check.ExecuteScalarAsync())!;
        if (exists == 0)
        {
            await tx.RollbackAsync();
            return Results.NotFound(new { error = $"Отдел id={r.DepId} не найден" });
        }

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
        await tx.RollbackAsync();
        return Results.Problem($"Транзакция откатана: {ex.Message}", statusCode: 500);
    }
});

// ============================================================
// Билет 5, задача 3: GET /employees (Dapper)
// ============================================================
app.MapGet("/employees", async () =>
{
    await using var conn = new NpgsqlConnection(cs);
    var rows = await conn.QueryAsync<EmployeeDto>(
        "SELECT id, dep_id, name, salary FROM employees ORDER BY id");
    return Results.Ok(rows);
});

// ============================================================
// Билет 5, задача 4: GET /employees/table (DataSet/DataAdapter/DataTable)
// ============================================================
app.MapGet("/employees/table", (decimal? minSalary) =>
{
    using var conn = new NpgsqlConnection(cs);
    using var da = new NpgsqlDataAdapter(
        "SELECT id, dep_id, name, salary FROM employees ORDER BY id", conn);
    da.MissingSchemaAction = MissingSchemaAction.AddWithKey;

    var ds = new DataSet("hr");
    da.Fill(ds, "employees");
    var dt = ds.Tables["employees"]!;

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
        totalRows    = dt.Rows.Count,
        filter       = string.IsNullOrEmpty(filter) ? "(нет)" : filter,
        filteredRows = selected.Length,
        sumSalary    = dt.Compute("SUM(salary)", filter),
        avgSalary    = dt.Compute("AVG(salary)", filter),
        rows
    });
});

// ============================================================
// Доп. 5.1: GET /departments/stats
// ============================================================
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

    var stats = await conn.QueryAsync<DepartmentStats>(sql);
    return Results.Ok(stats);
});

// ============================================================
// Доп. 5.2: POST /employees
// ============================================================
app.MapPost("/employees", async (AddEmpReq req) =>
{
    if (string.IsNullOrWhiteSpace(req.Name))
        return Results.BadRequest(new { error = "Name обязателен" });
    if (req.Salary < 0)
        return Results.BadRequest(new { error = "Salary не может быть отрицательной" });

    await using var conn = new NpgsqlConnection(cs);
    await conn.OpenAsync();

    await using var check = new NpgsqlCommand(
        "SELECT COUNT(1) FROM departments WHERE id = @id", conn);
    check.Parameters.AddWithValue("id", req.DepId);
    long exists = (long)(await check.ExecuteScalarAsync())!;
    if (exists == 0)
        return Results.NotFound(new { error = $"Отдел id={req.DepId} не найден" });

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

// ===================== модели (объявляются ПОСЛЕ app.Run()) =====================
record Raise(int DepId, decimal Delta);
record AddEmpReq(int DepId, string Name, decimal Salary);

class EmployeeDto
{
    public int Id { get; set; }
    public int? DepId { get; set; }
    public string Name { get; set; } = "";
    public decimal Salary { get; set; }
}

class DepartmentStats
{
    public int DepartmentId { get; set; }
    public string DepartmentName { get; set; } = "";
    public long EmpCount { get; set; }
    public decimal AvgSalary { get; set; }
}