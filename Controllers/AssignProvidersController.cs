
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using HomeServiceBooking.Data;
using HomeServiceBooking.Models;
using System;
using System.Collections.Generic;
using System.Linq;

namespace HomeServiceBooking.Controllers
{
    [Authorize(Roles = "Admin,Manager")]
    public class AssignProvidersController : Controller
    {
        private readonly DbConnectionFactory _factory;

        public AssignProvidersController(DbConnectionFactory factory)
        {
            _factory = factory;
        }

        // Show booking services and available providers
        public async Task<IActionResult> Index()
        {
            var bookingServices = new List<BookingService>();

            using var connection = _factory.CreateConnection();
            await connection.OpenAsync();

            // 1. Get Booking Services with Booking, Customer,
            // Customer User, Service and Category
            string bookingSql = @"
                SELECT
                    bs.BookingServiceID,
                    bs.BookingID,
                    bs.ServiceID,
                    bs.PriceAtBooking,

                    b.BookingDate,
                    b.ScheduledDate,
                    b.ScheduledTime,
                    b.Address,
                    b.Notes,
                    b.Status AS BookingStatus,
                    b.CustomerID,

                    c.CustomerID AS C_CustomerID,
                    c.UserID AS C_UserID,
                    c.Address AS CustomerAddress,

                    cu.UserID AS CU_UserID,
                    cu.FullName AS CustomerFullName,
                    cu.Email AS CustomerEmail,
                    cu.Phone AS CustomerPhone,
                    cu.Role AS CustomerRole,
                    cu.IsActive AS CustomerIsActive,
                    cu.CreatedAt AS CustomerCreatedAt,

                    s.ServiceID AS S_ServiceID,
                    s.CategoryID,
                    s.ServiceName,
                    s.Description AS ServiceDescription,
                    s.Price AS ServicePrice,
                    s.EstimatedDurationMinutes,
                    s.IsActive AS ServiceIsActive,

                    cat.CategoryID AS C_CategoryID,
                    cat.CategoryName,
                    cat.Description AS CategoryDescription,
                    cat.IsActive AS CategoryIsActive

                FROM BookingService bs
                LEFT JOIN Booking b
                    ON bs.BookingID = b.BookingID
                LEFT JOIN Customer c
                    ON b.CustomerID = c.CustomerID
                LEFT JOIN [Users] cu
                    ON c.UserID = cu.UserID
                LEFT JOIN [Service] s
                    ON bs.ServiceID = s.ServiceID
                LEFT JOIN Category cat
                    ON s.CategoryID = cat.CategoryID

                ORDER BY b.BookingDate DESC";

            using (var command = new SqlCommand(bookingSql, connection))
            using (var reader = await command.ExecuteReaderAsync())
            {
                while (await reader.ReadAsync())
                {
                    var bookingService = new BookingService
                    {
                        BookingServiceID = reader.GetInt32(
                            reader.GetOrdinal("BookingServiceID")),

                        BookingID = reader.GetInt32(
                            reader.GetOrdinal("BookingID")),

                        ServiceID = reader.GetInt32(
                            reader.GetOrdinal("ServiceID")),

                        PriceAtBooking = reader.GetDecimal(
                            reader.GetOrdinal("PriceAtBooking"))
                    };

                    // Booking
                    if (!reader.IsDBNull(reader.GetOrdinal("BookingDate")))
                    {
                        var booking = new Booking
                        {
                            BookingID = bookingService.BookingID,
                            BookingDate = reader.GetDateTime(
                                reader.GetOrdinal("BookingDate")),
                            ScheduledDate = reader.GetDateTime(
                                reader.GetOrdinal("ScheduledDate")),
                            ScheduledTime = reader.GetTimeSpan(
                                reader.GetOrdinal("ScheduledTime")),
                            Address = reader.GetString(
                                reader.GetOrdinal("Address")),
                            Notes = reader.IsDBNull(reader.GetOrdinal("Notes"))
                                ? null
                                : reader.GetString(reader.GetOrdinal("Notes")),
                            Status = reader.GetString(
                                reader.GetOrdinal("BookingStatus")),
                            CustomerID = reader.GetInt32(
                                reader.GetOrdinal("CustomerID"))
                        };

                        // Customer and Customer User
                        if (!reader.IsDBNull(reader.GetOrdinal("C_CustomerID")))
                        {
                            var customer = new Customer
                            {
                                CustomerID = reader.GetInt32(
                                    reader.GetOrdinal("C_CustomerID")),
                                UserID = reader.GetInt32(
                                    reader.GetOrdinal("C_UserID")),
                                Address = reader.IsDBNull(
                                    reader.GetOrdinal("CustomerAddress"))
                                    ? null
                                    : reader.GetString(
                                        reader.GetOrdinal("CustomerAddress"))
                            };

                            if (!reader.IsDBNull(reader.GetOrdinal("CU_UserID")))
                            {
                                customer.User = new User
                                {
                                    UserID = reader.GetInt32(
                                        reader.GetOrdinal("CU_UserID")),
                                    FullName = reader.GetString(
                                        reader.GetOrdinal("CustomerFullName")),
                                    Email = reader.GetString(
                                        reader.GetOrdinal("CustomerEmail")),
                                    Phone = reader.IsDBNull(
                                        reader.GetOrdinal("CustomerPhone"))
                                        ? null
                                        : reader.GetString(
                                            reader.GetOrdinal("CustomerPhone")),
                                    Role = reader.GetString(
                                        reader.GetOrdinal("CustomerRole")),
                                    IsActive = reader.GetBoolean(
                                        reader.GetOrdinal("CustomerIsActive")),
                                    CreatedAt = reader.GetDateTime(
                                        reader.GetOrdinal("CustomerCreatedAt"))
                                };
                            }

                            booking.Customer = customer;
                        }

                        bookingService.Booking = booking;
                    }

                    // Service and Category
                    if (!reader.IsDBNull(reader.GetOrdinal("S_ServiceID")))
                    {
                        var service = new Service
                        {
                            ServiceID = reader.GetInt32(
                                reader.GetOrdinal("S_ServiceID")),
                            CategoryID = reader.GetInt32(
                                reader.GetOrdinal("CategoryID")),
                            ServiceName = reader.GetString(
                                reader.GetOrdinal("ServiceName")),
                            Description = reader.IsDBNull(
                                reader.GetOrdinal("ServiceDescription"))
                                ? null
                                : reader.GetString(
                                    reader.GetOrdinal("ServiceDescription")),
                            Price = reader.GetDecimal(
                                reader.GetOrdinal("ServicePrice")),
                            EstimatedDurationMinutes = reader.IsDBNull(
                                reader.GetOrdinal("EstimatedDurationMinutes"))
                                ? null
                                : reader.GetInt32(
                                    reader.GetOrdinal("EstimatedDurationMinutes")),
                            IsActive = reader.GetBoolean(
                                reader.GetOrdinal("ServiceIsActive"))
                        };

                        if (!reader.IsDBNull(reader.GetOrdinal("C_CategoryID")))
                        {
                            service.Category = new Category
                            {
                                CategoryID = reader.GetInt32(
                                    reader.GetOrdinal("C_CategoryID")),
                                CategoryName = reader.GetString(
                                    reader.GetOrdinal("CategoryName")),
                                Description = reader.IsDBNull(
                                    reader.GetOrdinal("CategoryDescription"))
                                    ? null
                                    : reader.GetString(
                                        reader.GetOrdinal("CategoryDescription")),
                                IsActive = reader.GetBoolean(
                                    reader.GetOrdinal("CategoryIsActive"))
                            };
                        }

                        bookingService.Service = service;
                    }

                    bookingServices.Add(bookingService);
                }
            }

            // 2. Get Booking Assignments with Provider and User
            string assignmentSql = @"
                SELECT
                    ba.AssignmentID,
                    ba.BookingServiceID,
                    ba.ProviderID,
                    ba.AssignedAt,
                    ba.Status,
                    ba.AssignedBy,
                    ba.ConfirmedAt,

                    p.ProviderID AS P_ProviderID,
                    p.UserID AS P_UserID,
                    p.Description AS ProviderDescription,
                    p.Status AS ProviderStatus,

                    u.UserID AS U_UserID,
                    u.FullName AS ProviderFullName,
                    u.Email AS ProviderEmail,
                    u.Phone AS ProviderPhone,
                    u.Role AS ProviderRole,
                    u.IsActive AS ProviderIsActive,
                    u.CreatedAt AS ProviderCreatedAt

                FROM BookingAssignment ba
                LEFT JOIN Provider p
                    ON ba.ProviderID = p.ProviderID
                LEFT JOIN [Users] u
                    ON p.UserID = u.UserID";

            using (var command = new SqlCommand(assignmentSql, connection))
            using (var reader = await command.ExecuteReaderAsync())
            {
                while (await reader.ReadAsync())
                {
                    int bookingServiceID = reader.GetInt32(
                        reader.GetOrdinal("BookingServiceID"));

                    var bookingService = bookingServices.FirstOrDefault(
                        bs => bs.BookingServiceID == bookingServiceID);

                    if (bookingService == null)
                        continue;

                    var assignment = new BookingAssignment
                    {
                        AssignmentID = reader.GetInt32(
                            reader.GetOrdinal("AssignmentID")),
                        BookingServiceID = bookingServiceID,
                        ProviderID = reader.GetInt32(
                            reader.GetOrdinal("ProviderID")),
                        AssignedAt = reader.GetDateTime(
                            reader.GetOrdinal("AssignedAt")),
                        Status = reader.GetString(
                            reader.GetOrdinal("Status")),
                        AssignedBy = reader.IsDBNull(
                            reader.GetOrdinal("AssignedBy"))
                            ? null
                            : reader.GetInt32(
                                reader.GetOrdinal("AssignedBy")),
                        ConfirmedAt = reader.IsDBNull(
                            reader.GetOrdinal("ConfirmedAt"))
                            ? null
                            : reader.GetDateTime(
                                reader.GetOrdinal("ConfirmedAt"))
                    };

                    if (!reader.IsDBNull(reader.GetOrdinal("P_ProviderID")))
                    {
                        var provider = new Provider
                        {
                            ProviderID = reader.GetInt32(
                                reader.GetOrdinal("P_ProviderID")),
                            UserID = reader.GetInt32(
                                reader.GetOrdinal("P_UserID")),
                            Description = reader.IsDBNull(
                                reader.GetOrdinal("ProviderDescription"))
                                ? null
                                : reader.GetString(
                                    reader.GetOrdinal("ProviderDescription")),
                            Status = reader.GetString(
                                reader.GetOrdinal("ProviderStatus"))
                        };

                        if (!reader.IsDBNull(reader.GetOrdinal("U_UserID")))
                        {
                            provider.User = new User
                            {
                                UserID = reader.GetInt32(
                                    reader.GetOrdinal("U_UserID")),
                                FullName = reader.GetString(
                                    reader.GetOrdinal("ProviderFullName")),
                                Email = reader.GetString(
                                    reader.GetOrdinal("ProviderEmail")),
                                Phone = reader.IsDBNull(
                                    reader.GetOrdinal("ProviderPhone"))
                                    ? null
                                    : reader.GetString(
                                        reader.GetOrdinal("ProviderPhone")),
                                Role = reader.GetString(
                                    reader.GetOrdinal("ProviderRole")),
                                IsActive = reader.GetBoolean(
                                    reader.GetOrdinal("ProviderIsActive")),
                                CreatedAt = reader.GetDateTime(
                                    reader.GetOrdinal("ProviderCreatedAt"))
                            };
                        }

                        assignment.Provider = provider;
                    }

                    bookingService.BookingAssignments.Add(assignment);
                }
            }

            // 3. Get available providers grouped by the category they are skilled in.
            // Only providers with a matching ProviderSkills.CategoryID are offered for a service.
            var eligibleProvidersByCategory = new Dictionary<int, List<Provider>>();

            string providerSql = @"
                SELECT DISTINCT
                    ps.CategoryID,
                    p.ProviderID,
                    p.UserID,
                    p.Description,
                    p.Status,
                    u.FullName,
                    u.Email,
                    u.Phone,
                    u.Role,
                    u.IsActive,
                    u.CreatedAt
                FROM ProviderSkills ps
                INNER JOIN Provider p ON p.ProviderID = ps.ProviderID
                INNER JOIN [Users] u ON u.UserID = p.UserID
                WHERE p.Status = @Status
                  AND u.IsActive = 1
                ORDER BY ps.CategoryID, u.FullName";

            using (var command = new SqlCommand(providerSql, connection))
            {
                command.Parameters.AddWithValue("@Status", "Available");

                using (var reader = await command.ExecuteReaderAsync())
                {
                    while (await reader.ReadAsync())
                    {
                        int categoryId = reader.GetInt32(reader.GetOrdinal("CategoryID"));

                        if (!eligibleProvidersByCategory.TryGetValue(categoryId, out var categoryProviders))
                        {
                            categoryProviders = new List<Provider>();
                            eligibleProvidersByCategory[categoryId] = categoryProviders;
                        }

                        categoryProviders.Add(new Provider
                        {
                            ProviderID = reader.GetInt32(reader.GetOrdinal("ProviderID")),
                            UserID = reader.GetInt32(reader.GetOrdinal("UserID")),
                            Description = reader.IsDBNull(reader.GetOrdinal("Description"))
                                ? null : reader.GetString(reader.GetOrdinal("Description")),
                            Status = reader.GetString(reader.GetOrdinal("Status")),
                            User = new User
                            {
                                UserID = reader.GetInt32(reader.GetOrdinal("UserID")),
                                FullName = reader.GetString(reader.GetOrdinal("FullName")),
                                Email = reader.GetString(reader.GetOrdinal("Email")),
                                Phone = reader.IsDBNull(reader.GetOrdinal("Phone"))
                                    ? null : reader.GetString(reader.GetOrdinal("Phone")),
                                Role = reader.GetString(reader.GetOrdinal("Role")),
                                IsActive = reader.GetBoolean(reader.GetOrdinal("IsActive")),
                                CreatedAt = reader.GetDateTime(reader.GetOrdinal("CreatedAt"))
                            }
                        });
                    }
                }
            }


            // 4. Get providers who are actually available for each booking service.
            var eligibleProvidersByBooking = new Dictionary<int, List<Provider>>();

            foreach (var bookingService in bookingServices)
            {
                var eligibleProviders = new List<Provider>();

                if (bookingService.Booking == null ||
                    bookingService.Service == null)
                {
                    eligibleProvidersByBooking[bookingService.BookingServiceID] =
                        eligibleProviders;
                    continue;
                }

                int categoryId = bookingService.Service.CategoryID;
                DateTime scheduledDate = bookingService.Booking.ScheduledDate.Date;
                TimeSpan scheduledTime = bookingService.Booking.ScheduledTime;
                TimeSpan slotEnd = scheduledTime.Add(TimeSpan.FromHours(1));

                // ProviderAvailability uses 1=Monday through 5=Friday.
                int dayOfWeek = ((int)scheduledDate.DayOfWeek + 6) % 7 + 1;

                // Only Monday-Friday, within 7 AM-5 PM, excluding lunch.
                if (dayOfWeek < 1 || dayOfWeek > 5 ||
                    scheduledTime < TimeSpan.FromHours(7) ||
                    slotEnd > TimeSpan.FromHours(17) ||
                    (scheduledTime < TimeSpan.FromHours(12) &&
                     slotEnd > TimeSpan.FromHours(11)))
                {
                    eligibleProvidersByBooking[bookingService.BookingServiceID] =
                        eligibleProviders;
                    continue;
                }

                const string availableProviderSql = @"
        SELECT DISTINCT
            p.ProviderID,
            p.UserID,
            p.Description,
            p.Status,
            u.FullName,
            u.Email,
            u.Phone,
            u.Role,
            u.IsActive,
            u.CreatedAt
        FROM ProviderSkills ps
        INNER JOIN Provider p
            ON p.ProviderID = ps.ProviderID
        INNER JOIN [Users] u
            ON u.UserID = p.UserID
        INNER JOIN ProviderAvailability pa
            ON pa.ProviderID = p.ProviderID
        WHERE ps.CategoryID = @CategoryID
          AND p.Status = 'Available'
          AND u.IsActive = 1
          AND pa.DayOfWeek = @DayOfWeek
          AND pa.IsAvailable = 1
          AND pa.StartTime <= @ScheduledTime
          AND pa.EndTime >= @SlotEnd

          AND NOT EXISTS (
              SELECT 1
              FROM ProviderLeaveRequest pl
              WHERE pl.ProviderID = p.ProviderID
                AND pl.Status = 'Approved'
                AND @ScheduledDate BETWEEN pl.StartDate AND pl.EndDate
          )

          AND NOT EXISTS (
              SELECT 1
              FROM BookingAssignment ba
              INNER JOIN BookingService otherBs
                  ON otherBs.BookingServiceID = ba.BookingServiceID
              INNER JOIN Booking otherB
                  ON otherB.BookingID = otherBs.BookingID
              WHERE ba.ProviderID = p.ProviderID
                AND ba.BookingServiceID <> @BookingServiceID
                AND CAST(otherB.ScheduledDate AS date) = @ScheduledDate
                AND otherB.ScheduledTime = @ScheduledTime
                AND ba.Status IN ('Assigned', 'Started', 'In Progress')
          )
        ORDER BY u.FullName;";

                using (var command = new SqlCommand(availableProviderSql, connection))
                {
                    command.Parameters.Add("@CategoryID",
                        System.Data.SqlDbType.Int).Value = categoryId;

                    command.Parameters.Add("@DayOfWeek",
                        System.Data.SqlDbType.TinyInt).Value = dayOfWeek;

                    command.Parameters.Add("@ScheduledDate",
                        System.Data.SqlDbType.Date).Value = scheduledDate;

                    command.Parameters.Add("@ScheduledTime",
                        System.Data.SqlDbType.Time).Value = scheduledTime;

                    command.Parameters.Add("@SlotEnd",
                        System.Data.SqlDbType.Time).Value = slotEnd;

                    command.Parameters.Add("@BookingServiceID",
                        System.Data.SqlDbType.Int).Value =
                        bookingService.BookingServiceID;

                    using (var reader = await command.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            eligibleProviders.Add(new Provider
                            {
                                ProviderID = reader.GetInt32(
                                    reader.GetOrdinal("ProviderID")),

                                UserID = reader.GetInt32(
                                    reader.GetOrdinal("UserID")),

                                Description = reader.IsDBNull(
                                    reader.GetOrdinal("Description"))
                                    ? null
                                    : reader.GetString(
                                        reader.GetOrdinal("Description")),

                                Status = reader.GetString(
                                    reader.GetOrdinal("Status")),

                                User = new User
                                {
                                    UserID = reader.GetInt32(
                                        reader.GetOrdinal("UserID")),

                                    FullName = reader.GetString(
                                        reader.GetOrdinal("FullName")),

                                    Email = reader.GetString(
                                        reader.GetOrdinal("Email")),

                                    Phone = reader.IsDBNull(
                                        reader.GetOrdinal("Phone"))
                                        ? null
                                        : reader.GetString(
                                            reader.GetOrdinal("Phone")),

                                    Role = reader.GetString(
                                        reader.GetOrdinal("Role")),

                                    IsActive = reader.GetBoolean(
                                        reader.GetOrdinal("IsActive")),

                                    CreatedAt = reader.GetDateTime(
                                        reader.GetOrdinal("CreatedAt"))
                                }
                            });
                        }
                    }
                }

                eligibleProvidersByBooking[bookingService.BookingServiceID] =
                    eligibleProviders;
            }

            ViewBag.EligibleProvidersByBooking = eligibleProvidersByBooking;


            ViewBag.EligibleProvidersByCategory = eligibleProvidersByCategory;
            ViewBag.AvailableProviderCount = eligibleProvidersByCategory.Values
                .SelectMany(list => list)
                .Select(provider => provider.ProviderID)
                .Distinct()
                .Count();

            return View(bookingServices);
        }

        // Add eligible providers only when they are free for the booking date and time.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Assign(int bookingServiceID, List<int> providerIDs)
        {
            providerIDs = providerIDs?.Where(id => id > 0).Distinct().ToList()
                ?? new List<int>();

            if (providerIDs.Count == 0)
            {
                TempData["Error"] = "Please select at least one team member.";
                return RedirectToAction(nameof(Index));
            }

            using var connection = _factory.CreateConnection();
            await connection.OpenAsync();
            using var transaction = (SqlTransaction)await connection.BeginTransactionAsync();

            try
            {
                // Get the service category and the exact date/time requested by the customer.
                const string bookingSql = @"
                    SELECT s.CategoryID, b.ScheduledDate, b.ScheduledTime
                    FROM BookingService bs
                    INNER JOIN [Service] s ON s.ServiceID = bs.ServiceID
                    INNER JOIN Booking b ON b.BookingID = bs.BookingID
                    WHERE bs.BookingServiceID = @BookingServiceID;";

                int categoryId;
                DateTime scheduledDate;
                TimeSpan scheduledTime;

                using (var command = new SqlCommand(bookingSql, connection, transaction))
                {
                    command.Parameters.Add("@BookingServiceID", System.Data.SqlDbType.Int)
                        .Value = bookingServiceID;

                    using var reader = await command.ExecuteReaderAsync();
                    if (!await reader.ReadAsync())
                    {
                        await transaction.RollbackAsync();
                        return NotFound();
                    }

                    categoryId = reader.GetInt32(reader.GetOrdinal("CategoryID"));
                    scheduledDate = reader.GetDateTime(reader.GetOrdinal("ScheduledDate")).Date;
                    scheduledTime = reader.GetTimeSpan(reader.GetOrdinal("ScheduledTime"));
                }

                // Work is booked in one-hour slots: 07:00-11:00 and 12:00-17:00.
                // Reject non-hour start times, lunch time, and times outside working hours.
                var validSlots = new HashSet<TimeSpan>
                {
                    new TimeSpan(7, 0, 0), new TimeSpan(8, 0, 0),
                    new TimeSpan(9, 0, 0), new TimeSpan(10, 0, 0),
                    new TimeSpan(12, 0, 0), new TimeSpan(13, 0, 0),
                    new TimeSpan(14, 0, 0), new TimeSpan(15, 0, 0),
                    new TimeSpan(16, 0, 0)
                };

                if (!validSlots.Contains(scheduledTime))
                {
                    await transaction.RollbackAsync();
                    TempData["Error"] =
                        "This booking time is outside working hours or during the 11:00 AM–12:00 PM lunch break.";
                    return RedirectToAction(nameof(Index));
                }

                // ProviderAvailability uses 1=Monday through 5=Friday.
                int dayOfWeek = ((int)scheduledDate.DayOfWeek + 6) % 7 + 1;
                if (dayOfWeek < 1 || dayOfWeek > 5)
                {
                    await transaction.RollbackAsync();
                    TempData["Error"] = "Providers can only be assigned Monday through Friday.";
                    return RedirectToAction(nameof(Index));
                }

                foreach (int providerId in providerIDs)
                {
                    // Keep the category/skill restriction and active-provider check.
                    const string eligibilitySql = @"
                        SELECT COUNT(1)
                        FROM Provider p
                        INNER JOIN ProviderSkills ps ON ps.ProviderID = p.ProviderID
                        INNER JOIN [Users] u ON u.UserID = p.UserID
                        WHERE p.ProviderID = @ProviderID
                          AND p.Status = 'Available'
                          AND u.IsActive = 1
                          AND ps.CategoryID = @CategoryID;";

                    using (var command = new SqlCommand(eligibilitySql, connection, transaction))
                    {
                        command.Parameters.Add("@ProviderID", System.Data.SqlDbType.Int).Value = providerId;
                        command.Parameters.Add("@CategoryID", System.Data.SqlDbType.Int).Value = categoryId;

                        int eligible = Convert.ToInt32(await command.ExecuteScalarAsync());
                        if (eligible == 0)
                        {
                            await transaction.RollbackAsync();
                            TempData["Error"] =
                                "A selected provider is inactive, unavailable, or does not have the required service category skill.";
                            return RedirectToAction(nameof(Index));
                        }
                    }

                    // The provider must have an enabled weekly schedule covering the full one-hour slot.
                    const string scheduleSql = @"
                        SELECT COUNT(1)
                        FROM ProviderAvailability
                        WHERE ProviderID = @ProviderID
                          AND DayOfWeek = @DayOfWeek
                          AND IsAvailable = 1
                          AND StartTime <= @ScheduledTime
                          AND EndTime >= @SlotEnd;";

                    using (var command = new SqlCommand(scheduleSql, connection, transaction))
                    {
                        command.Parameters.Add("@ProviderID", System.Data.SqlDbType.Int).Value = providerId;
                        command.Parameters.Add("@DayOfWeek", System.Data.SqlDbType.TinyInt).Value = dayOfWeek;
                        command.Parameters.Add("@ScheduledTime", System.Data.SqlDbType.Time).Value = scheduledTime;
                        command.Parameters.Add("@SlotEnd", System.Data.SqlDbType.Time).Value = scheduledTime.Add(TimeSpan.FromHours(1));

                        int scheduled = Convert.ToInt32(await command.ExecuteScalarAsync());
                        if (scheduled == 0)
                        {
                            await transaction.RollbackAsync();
                            TempData["Error"] =
                                "A selected provider does not have working availability for this weekday and time.";
                            return RedirectToAction(nameof(Index));
                        }
                    }

                    // Approved leave blocks assignment. Pending or rejected leave does not.
                    const string leaveSql = @"
                        SELECT COUNT(1)
                        FROM ProviderLeaveRequest
                        WHERE ProviderID = @ProviderID
                          AND Status = 'Approved'
                          AND @ScheduledDate BETWEEN StartDate AND EndDate;";

                    using (var command = new SqlCommand(leaveSql, connection, transaction))
                    {
                        command.Parameters.Add("@ProviderID", System.Data.SqlDbType.Int).Value = providerId;
                        command.Parameters.Add("@ScheduledDate", System.Data.SqlDbType.Date).Value = scheduledDate;

                        int onLeave = Convert.ToInt32(await command.ExecuteScalarAsync());
                        if (onLeave > 0)
                        {
                            await transaction.RollbackAsync();
                            TempData["Error"] = "A selected provider has approved leave on the booking date.";
                            return RedirectToAction(nameof(Index));
                        }
                    }

                    // Active assignments occupy the one-hour slot. Completed (Unpaid) does not.
                    // Exclude this booking service so an already-assigned provider is not treated as a conflict.
                    const string conflictSql = @"
                        SELECT COUNT(1)
                        FROM BookingAssignment ba
                        INNER JOIN BookingService otherBs
                            ON otherBs.BookingServiceID = ba.BookingServiceID
                        INNER JOIN Booking otherB
                            ON otherB.BookingID = otherBs.BookingID
                        WHERE ba.ProviderID = @ProviderID
                          AND ba.BookingServiceID <> @BookingServiceID
                          AND CAST(otherB.ScheduledDate AS date) = @ScheduledDate
                          AND otherB.ScheduledTime = @ScheduledTime
                          AND ba.Status IN ('Assigned', 'Started', 'In Progress');";

                    using (var command = new SqlCommand(conflictSql, connection, transaction))
                    {
                        command.Parameters.Add("@ProviderID", System.Data.SqlDbType.Int).Value = providerId;
                        command.Parameters.Add("@BookingServiceID", System.Data.SqlDbType.Int).Value = bookingServiceID;
                        command.Parameters.Add("@ScheduledDate", System.Data.SqlDbType.Date).Value = scheduledDate;
                        command.Parameters.Add("@ScheduledTime", System.Data.SqlDbType.Time).Value = scheduledTime;

                        int conflict = Convert.ToInt32(await command.ExecuteScalarAsync());
                        if (conflict > 0)
                        {
                            await transaction.RollbackAsync();
                            TempData["Error"] =
                                "A selected provider already has another active booking at this date and time. Please choose another provider.";
                            return RedirectToAction(nameof(Index));
                        }
                    }
                }

                // Insert only missing assignments. Existing assignments and their progress are preserved.
                const string insertSql = @"
                    IF NOT EXISTS (
                        SELECT 1
                        FROM BookingAssignment
                        WHERE BookingServiceID = @BookingServiceID
                          AND ProviderID = @ProviderID
                    )
                    BEGIN
                        INSERT INTO BookingAssignment
                            (BookingServiceID, ProviderID, AssignedAt, Status)
                        VALUES
                            (@BookingServiceID, @ProviderID, SYSDATETIME(), 'Assigned');
                    END";

                int addedCount = 0;
                foreach (int providerId in providerIDs)
                {
                    using var insertCommand = new SqlCommand(insertSql, connection, transaction);
                    insertCommand.Parameters.Add("@BookingServiceID", System.Data.SqlDbType.Int).Value = bookingServiceID;
                    insertCommand.Parameters.Add("@ProviderID", System.Data.SqlDbType.Int).Value = providerId;
                    addedCount += await insertCommand.ExecuteNonQueryAsync();
                }

                await transaction.CommitAsync();
                TempData["Success"] = addedCount > 0
                    ? $"{addedCount} team member(s) assigned successfully."
                    : "The selected team members were already assigned.";

                return RedirectToAction(nameof(Index));
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }
        }

    }
}
