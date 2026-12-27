
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using HomeServiceBooking.Data;
using HomeServiceBooking.Models;
using System.Data;

namespace HomeServiceBooking.Controllers
{
    [Authorize(Roles = "Admin,Manager")]
    public class ReportsController : Controller
    {
        private readonly DbConnectionFactory _connectionFactory;

        public ReportsController(DbConnectionFactory connectionFactory)
        {
            _connectionFactory = connectionFactory;
        }

        public async Task<IActionResult> Index(
            DateTime? startDate,
            DateTime? endDate)
        {
            // All Time by default.
            // Only filter when user selects a date.
            DateTime? start = startDate?.Date;
            DateTime? endExclusive = endDate?.Date.AddDays(1);

            if (start.HasValue && endDate.HasValue &&
                endDate.Value.Date < start.Value)
            {
                ModelState.AddModelError(
                    "",
                    "End date cannot be earlier than start date.");

                endExclusive = start.Value.AddDays(1);
            }

            var bookingServices = new List<BookingService>();

            using var connection = _connectionFactory.CreateConnection();
            await connection.OpenAsync();

            // 1. Get booking services
            const string bookingSql = @"
                SELECT
                    bs.BookingServiceID,
                    bs.BookingID,
                    bs.ServiceID,
                    bs.PriceAtBooking,

                    b.CustomerID,
                    b.BookingDate,
                    b.ScheduledDate,
                    b.ScheduledTime,
                    b.Address,
                    b.Notes,

                    COALESCE(latest.Status, b.Status) AS Status,

                    s.ServiceName,
                    s.Description AS ServiceDescription,
                    s.Price AS ServicePrice,
                    s.EstimatedDurationMinutes,
                    s.IsActive

                FROM BookingService bs
                INNER JOIN Booking b
                    ON bs.BookingID = b.BookingID
                INNER JOIN Service s
                    ON bs.ServiceID = s.ServiceID

                OUTER APPLY
                (
                    SELECT TOP 1 ba.Status
                    FROM BookingAssignment ba
                    WHERE ba.BookingServiceID = bs.BookingServiceID
                    ORDER BY
                        ba.AssignedAt DESC,
                        ba.AssignmentID DESC
                ) latest

                WHERE (@StartDate IS NULL
                       OR b.ScheduledDate >= @StartDate)
                  AND (@EndDate IS NULL
                       OR b.ScheduledDate < @EndDate)

                ORDER BY b.ScheduledDate DESC";

            using (var command = new SqlCommand(bookingSql, connection))
            {
                command.Parameters.Add("@StartDate", SqlDbType.DateTime)
                    .Value = (object?)start ?? DBNull.Value;

                command.Parameters.Add("@EndDate", SqlDbType.DateTime)
                    .Value = (object?)endExclusive ?? DBNull.Value;

                using var reader = await command.ExecuteReaderAsync();

                while (await reader.ReadAsync())
                {
                    var booking = new Booking
                    {
                        BookingID = reader.GetInt32(
                            reader.GetOrdinal("BookingID")),

                        CustomerID = reader.GetInt32(
                            reader.GetOrdinal("CustomerID")),

                        BookingDate = reader.GetDateTime(
                            reader.GetOrdinal("BookingDate")),

                        ScheduledDate = reader.GetDateTime(
                            reader.GetOrdinal("ScheduledDate")),

                        ScheduledTime = reader.GetTimeSpan(
                            reader.GetOrdinal("ScheduledTime")),

                        Address = reader.GetString(
                            reader.GetOrdinal("Address")),

                        Notes = reader.IsDBNull(
                            reader.GetOrdinal("Notes"))
                            ? null
                            : reader.GetString(
                                reader.GetOrdinal("Notes")),

                        Status = reader.GetString(
                            reader.GetOrdinal("Status"))
                    };

                    var service = new Service
                    {
                        ServiceID = reader.GetInt32(
                            reader.GetOrdinal("ServiceID")),

                        ServiceName = reader.GetString(
                            reader.GetOrdinal("ServiceName")),

                        Description = reader.IsDBNull(
                            reader.GetOrdinal("ServiceDescription"))
                            ? null
                            : reader.GetString(
                                reader.GetOrdinal("ServiceDescription")),

                        Price = reader.GetDecimal(
                            reader.GetOrdinal("ServicePrice")),

                        EstimatedDurationMinutes =
                            reader.IsDBNull(
                                reader.GetOrdinal("EstimatedDurationMinutes"))
                                ? null
                                : reader.GetInt32(
                                    reader.GetOrdinal("EstimatedDurationMinutes")),

                        IsActive = reader.GetBoolean(
                            reader.GetOrdinal("IsActive"))
                    };

                    var bookingService = new BookingService
                    {
                        BookingServiceID = reader.GetInt32(
                            reader.GetOrdinal("BookingServiceID")),

                        BookingID = reader.GetInt32(
                            reader.GetOrdinal("BookingID")),

                        ServiceID = reader.GetInt32(
                            reader.GetOrdinal("ServiceID")),

                        PriceAtBooking = reader.GetDecimal(
                            reader.GetOrdinal("PriceAtBooking")),

                        Booking = booking,
                        Service = service
                    };

                    booking.BookingServices.Add(bookingService);
                    bookingServices.Add(bookingService);
                }
            }

            // 2. Count all bookings directly from Booking table
            // This avoids missing bookings that have no BookingService row.
            int totalBookings = 0;

            const string totalBookingSql = @"
                SELECT COUNT(*)
                FROM Booking b
                WHERE (@StartDate IS NULL
                       OR b.ScheduledDate >= @StartDate)
                  AND (@EndDate IS NULL
                       OR b.ScheduledDate < @EndDate)";

            using (var command = new SqlCommand(
                totalBookingSql, connection))
            {
                command.Parameters.Add("@StartDate", SqlDbType.DateTime)
                    .Value = (object?)start ?? DBNull.Value;

                command.Parameters.Add("@EndDate", SqlDbType.DateTime)
                    .Value = (object?)endExclusive ?? DBNull.Value;

                totalBookings = Convert.ToInt32(
                    await command.ExecuteScalarAsync());
            }

            // 3. Calculate completed bookings
            int completedBookings = bookingServices
                .Where(bs =>
                    string.Equals(
                        bs.Booking?.Status,
                        "Completed",
                        StringComparison.OrdinalIgnoreCase)
                    ||
                    string.Equals(
                        bs.Booking?.Status,
                        "Completed (Unpaid)",
                        StringComparison.OrdinalIgnoreCase))
                .Select(bs => bs.BookingID)
                .Distinct()
                .Count();

            // 4. Calculate revenue from paid payments
            decimal totalRevenue = 0;

            const string paymentSql = @"
                SELECT ISNULL(SUM(Amount), 0)
                FROM Payment
                WHERE PaymentStatus = 'Paid'
                  AND (@StartDate IS NULL
                       OR PaymentDate >= @StartDate)
                  AND (@EndDate IS NULL
                       OR PaymentDate < @EndDate)";

            using (var command = new SqlCommand(
                paymentSql, connection))
            {
                command.Parameters.Add("@StartDate", SqlDbType.DateTime)
                    .Value = (object?)start ?? DBNull.Value;

                command.Parameters.Add("@EndDate", SqlDbType.DateTime)
                    .Value = (object?)endExclusive ?? DBNull.Value;

                totalRevenue = Convert.ToDecimal(
                    await command.ExecuteScalarAsync());
            }

            // 5. Count available providers
            int availableProviders = 0;

            const string providerSql = @"
                SELECT COUNT(*)
                FROM Provider
                WHERE Status = 'Available'";

            using (var command = new SqlCommand(
                providerSql, connection))
            {
                availableProviders = Convert.ToInt32(
                    await command.ExecuteScalarAsync());
            }

            // 6. Send values to the view
            ViewBag.StartDate = start?.ToString("yyyy-MM-dd") ?? "";
            ViewBag.EndDate = endDate?.ToString("yyyy-MM-dd") ?? "";

            ViewBag.TotalBookings = totalBookings;
            ViewBag.CompletedBookings = completedBookings;
            ViewBag.TotalRevenue = totalRevenue;
            ViewBag.AvailableProviders = availableProviders;
            ViewBag.BookingServices = bookingServices;

            ViewBag.InProgressBookings = bookingServices
                .Where(bs => string.Equals(
                    bs.Booking?.Status,
                    "In Progress",
                    StringComparison.OrdinalIgnoreCase))
                .Select(bs => bs.BookingID)
                .Distinct()
                .Count();

            ViewBag.PendingPaymentBookings = bookingServices
                .Where(bs => string.Equals(
                    bs.Booking?.Status,
                    "Completed (Unpaid)",
                    StringComparison.OrdinalIgnoreCase))
                .Select(bs => bs.BookingID)
                .Distinct()
                .Count();

            ViewBag.CancelledBookings = bookingServices
                .Where(bs => string.Equals(
                    bs.Booking?.Status,
                    "Cancelled",
                    StringComparison.OrdinalIgnoreCase))
                .Select(bs => bs.BookingID)
                .Distinct()
                .Count();

            return View(bookingServices);
        }
    }
}
