
using HomeServiceBooking.Data;
using HomeService.Frontend.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using System.Data;
using System.Security.Claims;

namespace HomeServiceBooking.Areas.Customer.Controllers;

[Area("Customer")]
[Authorize(Roles = "Customer")]
public class CartController(DbConnectionFactory factory) : Controller
{
    // Get CustomerID from the currently logged-in user.
    private async Task<int?> GetCustomerId(SqlConnection connection)
    {
        var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (!int.TryParse(userIdValue, out int userId))
            return null;

        await using var command = new SqlCommand(
            "SELECT CustomerID FROM Customer WHERE UserID = @UserID",
            connection);

        command.Parameters.Add("@UserID", SqlDbType.Int).Value = userId;

        var result = await command.ExecuteScalarAsync();

        return result == null || result == DBNull.Value
            ? null
            : Convert.ToInt32(result);
    }

    // Get the customer's existing cart or create one.
    private async Task<int> GetOrCreateCartId(
        SqlConnection connection,
        SqlTransaction transaction,
        int customerId)
    {
        await using var command = new SqlCommand(@"
            SELECT CartID
            FROM Cart WITH (UPDLOCK, HOLDLOCK)
            WHERE CustomerID = @CustomerID;",
            connection, transaction);

        command.Parameters.Add("@CustomerID", SqlDbType.Int).Value = customerId;

        var result = await command.ExecuteScalarAsync();

        if (result != null)
            return Convert.ToInt32(result);

        await using var insert = new SqlCommand(@"
            INSERT INTO Cart (CustomerID)
            OUTPUT INSERTED.CartID
            VALUES (@CustomerID);",
            connection, transaction);

        insert.Parameters.Add("@CustomerID", SqlDbType.Int).Value = customerId;

        return Convert.ToInt32(await insert.ExecuteScalarAsync());
    }

    // Display cart items.
    public async Task<IActionResult> Index()
    {
        var lines = new List<CartLine>();

        await using var connection = factory.CreateConnection();
        await connection.OpenAsync();

        var customerId = await GetCustomerId(connection);

        if (customerId == null)
            return RedirectToAction("Login", "Account");

        const string sql = @"
            SELECT s.ServiceID, s.ServiceName, c.CategoryName,
                   ISNULL(s.Description, ''),
                   s.Price,
                   ISNULL(s.EstimatedDurationMinutes, 60),
                   s.ImagePath
            FROM Cart ca
            INNER JOIN CartItem ci ON ci.CartID = ca.CartID
            INNER JOIN [Service] s ON s.ServiceID = ci.ServiceID
            INNER JOIN Category c ON c.CategoryID = s.CategoryID
            WHERE ca.CustomerID = @CustomerID
              AND s.IsActive = 1
              AND c.IsActive = 1
            ORDER BY ci.AddedAt DESC;";

        await using var command = new SqlCommand(sql, connection);

        command.Parameters.Add("@CustomerID", SqlDbType.Int).Value = customerId.Value;

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            lines.Add(new CartLine
            {
                Service = new ServiceItem
                {
                    Id = reader.GetInt32(0),
                    Name = reader.GetString(1),
                    Category = reader.GetString(2),
                    Description = reader.GetString(3),
                    Price = reader.GetDecimal(4),
                    DurationMinutes = reader.GetInt32(5),
                    ImagePath = reader.IsDBNull(6) ? null : reader.GetString(6)
                },
                Quantity = 1
            });
        }

        return View(lines);
    }

    // Add service to the logged-in customer's cart.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Add(int id)
    {
        await using var connection = factory.CreateConnection();
        await connection.OpenAsync();

        var customerId = await GetCustomerId(connection);

        if (customerId == null)
            return RedirectToAction("Login", "Account");

        await using var transaction =
            (SqlTransaction)await connection.BeginTransactionAsync(
                IsolationLevel.Serializable);

        try
        {
            // Check whether the service is active.
            await using var check = new SqlCommand(@"
                SELECT COUNT(1)
                FROM [Service] s
                INNER JOIN Category c ON c.CategoryID = s.CategoryID
                WHERE s.ServiceID = @ServiceID
                  AND s.IsActive = 1
                  AND c.IsActive = 1;",
                connection, transaction);

            check.Parameters.Add("@ServiceID", SqlDbType.Int).Value = id;

            if (Convert.ToInt32(await check.ExecuteScalarAsync()) == 0)
            {
                await transaction.RollbackAsync();

                TempData["Notice"] = "This service is currently unavailable.";
                return RedirectToAction("Index", "Services");
            }

            // Find or create this customer's cart.
            int cartId = await GetOrCreateCartId(
                connection, transaction, customerId.Value);

            // Add only if the service is not already in the cart.
            await using var addItem = new SqlCommand(@"
                IF NOT EXISTS (
                    SELECT 1
                    FROM CartItem
                    WHERE CartID = @CartID AND ServiceID = @ServiceID
                )
                BEGIN
                    INSERT INTO CartItem (CartID, ServiceID)
                    VALUES (@CartID, @ServiceID);
                END;",
                connection, transaction);

            addItem.Parameters.Add("@CartID", SqlDbType.Int).Value = cartId;
            addItem.Parameters.Add("@ServiceID", SqlDbType.Int).Value = id;

            await addItem.ExecuteNonQueryAsync();

            await using var updateCart = new SqlCommand(@"
                UPDATE Cart
                SET UpdatedAt = SYSDATETIME()
                WHERE CartID = @CartID;",
                connection, transaction);

            updateCart.Parameters.Add("@CartID", SqlDbType.Int).Value = cartId;
            await updateCart.ExecuteNonQueryAsync();

            await transaction.CommitAsync();

            TempData["Notice"] = "Service added to your cart.";
            return RedirectToAction(nameof(Index));
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    // Remove service from the logged-in customer's cart.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Remove(int id)
    {
        await using var connection = factory.CreateConnection();
        await connection.OpenAsync();

        var customerId = await GetCustomerId(connection);

        if (customerId == null)
            return RedirectToAction("Login", "Account");

        await using var command = new SqlCommand(@"
            DELETE ci
            FROM CartItem ci
            INNER JOIN Cart ca ON ca.CartID = ci.CartID
            WHERE ca.CustomerID = @CustomerID
              AND ci.ServiceID = @ServiceID;

            UPDATE Cart
            SET UpdatedAt = SYSDATETIME()
            WHERE CustomerID = @CustomerID;",
            connection);

        command.Parameters.Add("@CustomerID", SqlDbType.Int).Value = customerId.Value;
        command.Parameters.Add("@ServiceID", SqlDbType.Int).Value = id;

        await command.ExecuteNonQueryAsync();

        TempData["Notice"] = "The selected service was removed from your cart.";

        return RedirectToAction(nameof(Index));
    }
}
