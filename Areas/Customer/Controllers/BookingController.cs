
using HomeServiceBooking.Data;
using HomeService.Frontend.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Data.SqlClient;
using System.Data;
using System.Globalization;

namespace HomeServiceBooking.Areas.Customer.Controllers;

[Area("Customer")]
public class BookingController(DbConnectionFactory factory) : Controller
{
    // GET: Create Booking
    [Authorize(Roles = "Customer")]
    [HttpGet]
    public async Task<IActionResult> Create(int serviceId = 0, string service = "")
    {
        var m = new BookingInput
        {
            ServiceName = service,
            Date = GetNextWorkingDay(DateTime.Today)
        };

        if (serviceId > 0)
        {
            await using var cn = factory.CreateConnection();
            await cn.OpenAsync();

            using var cmd = new SqlCommand(
                @"SELECT
                DB_NAME() AS DatabaseName,
                @@SERVERNAME AS ServerName,
                ServiceName,
                Price
              FROM [Service]
              WHERE ServiceID = @id AND IsActive = 1", cn);

            cmd.Parameters.AddWithValue("@id", serviceId);

            using var reader = await cmd.ExecuteReaderAsync();

            if (await reader.ReadAsync())
            {
                m.ServiceName = reader["ServiceName"].ToString() ?? service;
                m.ServicePrice = Convert.ToDecimal(reader["Price"]);
                m.ServiceId = serviceId;

                ViewBag.DatabaseName = reader["DatabaseName"].ToString();
                ViewBag.ServerName = reader["ServerName"].ToString();
                ViewBag.DebugPrice = m.ServicePrice;
            }
        }

        return View(m);
    }

    // POST: Save Booking
    [Authorize(Roles = "Customer")]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(BookingInput input)
    {
        // Prevent booking past dates
        if (input.Date.Date < DateTime.Today)
        {
            ModelState.AddModelError(
                "Date",
                "Please select a future date.");

            return View(input);
        }

        // Prevent booking on Saturday and Sunday
        if (input.Date.DayOfWeek == DayOfWeek.Saturday ||
            input.Date.DayOfWeek == DayOfWeek.Sunday)
        {
            ModelState.AddModelError(
                "Date",
                "Bookings are only available from Monday to Friday. Please select a weekday.");

            return View(input);
        }
        if (!DateTime.TryParse(
            input.Time,
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out var parsedTime))
        {
            ModelState.AddModelError("Time", "Invalid time.");
            return View(input);
        }

        var time = parsedTime.TimeOfDay;

        if (input.ServiceId <= 0)
        {
            ModelState.AddModelError(
                "ServiceId",
                "Please select a service from the service list.");

            return View(input);
        }

        int userId = int.Parse(
            User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)!.Value);

        await using var cn = factory.CreateConnection();
        await cn.OpenAsync();

        await using var tx = await cn.BeginTransactionAsync();

        try
        {
            int customerId;

            using (var c = new SqlCommand(
                "SELECT CustomerID FROM Customer WHERE UserID = @uid",
                cn, (SqlTransaction)tx))
            {
                c.Parameters.AddWithValue("@uid", userId);

                var v = await c.ExecuteScalarAsync();

                if (v == null)
                {
                    throw new InvalidOperationException(
                        "Customer profile was not found. Please contact the administrator.");
                }

                customerId = Convert.ToInt32(v);
            }

            using var b = new SqlCommand(
                @"INSERT INTO Booking
                  (CustomerID, BookingDate, ScheduledDate, ScheduledTime,
                   Address, Notes, Status)
                  OUTPUT INSERTED.BookingID
                  VALUES
                  (@cid, @now, @date, @time, @address, @notes, 'Pending')",
                cn, (SqlTransaction)tx);

            b.Parameters.AddWithValue("@cid", customerId);
            b.Parameters.Add("@now", SqlDbType.DateTime2).Value = DateTime.Now;
            b.Parameters.Add("@date", SqlDbType.Date).Value = input.Date.Date;
            b.Parameters.Add("@time", SqlDbType.Time).Value = time;
            b.Parameters.Add("@address", SqlDbType.NVarChar, 255).Value = input.Address;
            b.Parameters.Add("@notes", SqlDbType.NVarChar, 1000).Value =
                (object?)input.Instructions ?? DBNull.Value;

            int bookingId = Convert.ToInt32(await b.ExecuteScalarAsync());

            using var bs = new SqlCommand(
                @"INSERT INTO BookingService
                  (BookingID, ServiceID, PriceAtBooking)
                  SELECT @bid, ServiceID, Price
                  FROM [Service]
                  WHERE ServiceID = @sid AND IsActive = 1",
                cn, (SqlTransaction)tx);

            bs.Parameters.AddWithValue("@bid", bookingId);
            bs.Parameters.AddWithValue("@sid", input.ServiceId);

            if (await bs.ExecuteNonQueryAsync() != 1)
            {
                throw new InvalidOperationException(
                    "Selected service is unavailable.");
            }

            await tx.CommitAsync();

            // Show booking success popup after saving successfully
            TempData["BookingConfirmed"] = "true";

            return RedirectToAction(nameof(Create), new
            {
                serviceId = input.ServiceId,
                service = input.ServiceName
            });
        }
        catch
        {
            await tx.RollbackAsync();
            throw;
        }
    }

    public IActionResult Confirm() =>
        RedirectToAction("Index", "Bookings", new { area = "Customer" });

    public IActionResult Payment() =>
        RedirectToAction("Index", "Bookings", new { area = "Customer" });

    public IActionResult Receipt() =>
        RedirectToAction("Index", "Bookings", new { area = "Customer" });

    private static DateTime GetNextWorkingDay(DateTime date)
    {
        date = date.AddDays(1);

        while (date.DayOfWeek == DayOfWeek.Saturday ||
               date.DayOfWeek == DayOfWeek.Sunday)
        {
            date = date.AddDays(1);
        }

        return date;
    }
}
