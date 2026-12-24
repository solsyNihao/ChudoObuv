using ChudoObuv.Models;
using Npgsql;

namespace ChudoObuv.Services;

public static class Database
{
    private static NpgsqlConnection CreateConnection(string password)
    {
        var settings = new NpgsqlConnectionStringBuilder
        {
            Host = "localhost",
            Port = 5432,
            Database = "chudo_obuv",
            Username = "postgres",
            Password = password,
            Timeout = 5
        };
        return new NpgsqlConnection(settings.ConnectionString);
    }

    public static async Task<List<Product>> LoadAsync(
        string password, DateOnly calculationDate)
    {
        var currentStart = new DateOnly(calculationDate.Year, calculationDate.Month, 1);
        var previousStart = currentStart.AddMonths(-1);
        const string sql = """
            SELECT p.product_id, p.product_name, p.manufacturer, p.category,
                   COALESCE(p.composition, ''), COALESCE(p.image_path, ''), p.price,
                   COALESCE((SELECT SUM(s.quantity_available)
                             FROM public.stock_items s
                             WHERE s.product_id = p.product_id), 0) AS pairs,
                   NOT EXISTS (
                       SELECT 1
                       FROM public.stock_items si
                       JOIN public.order_items i ON i.stock_item_id = si.stock_item_id
                       JOIN public.orders o ON o.order_id = i.order_id
                       WHERE si.product_id = p.product_id
                         AND o.order_date >= @previousStart
                         AND o.order_date < @currentStart
                   ) AS has_discount,
                    COALESCE(p.description, '')
            FROM public.products p
            ORDER BY p.product_id
            """;

        var products = new List<Product>();
        await using var connection = CreateConnection(password);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("previousStart", previousStart);
        command.Parameters.AddWithValue("currentStart", currentStart);
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var product = new Product(
                reader.GetInt32(0), reader.GetString(1), reader.GetString(2),
                reader.GetString(3), reader.GetString(4), reader.GetString(5),
                reader.GetDecimal(6), reader.GetInt64(7), reader.GetBoolean(8),
                reader.GetString(9));
               
            products.Add(product);
        }
        return products;

    }
    public static async Task<Customer?> LoginAsync(string password, string login)
    {
        const string sql = """
        SELECT user_id, concat_ws(' ', last_name, first_name, middle_name), role
        FROM public.users WHERE login = @login
        """;
        await using var db = CreateConnection(password);
        await db.OpenAsync();
        await using var cmd = new NpgsqlCommand(sql, db);
        cmd.Parameters.AddWithValue("login", login);
        await using var r = await cmd.ExecuteReaderAsync();
        return await r.ReadAsync() ? new Customer(r.GetInt32(0), r.GetString(1), r.GetString(2)) : null;
    }
    public record Customer(int Id, string Name, string Role);
}