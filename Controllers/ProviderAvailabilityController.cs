
using HomeServiceBooking.Data;
using HomeServiceBooking.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Data.SqlClient;
using System.Data;

namespace HomeServiceBooking.Controllers
{
    [Authorize(Roles = "Admin,Manager")]
    public class ProviderAvailabilityController : Controller
    {
        private readonly DbConnectionFactory _factory;

        public ProviderAvailabilityController(DbConnectionFactory factory)
        {
            _factory = factory;
        }

        // READ


        public async Task<IActionResult> Index(DateTime? date)
        {
            DateTime selectedDate = (date ?? DateTime.Today).Date;
            ViewBag.SelectedDate = selectedDate.ToString("yyyy-MM-dd");

            // ProviderAvailability uses 1 = Monday ... 5 = Friday.
            int dayOfWeek = selectedDate.DayOfWeek == DayOfWeek.Sunday
                ? 7
                : (int)selectedDate.DayOfWeek;

            var result = new List<ProviderAvailabilityViewModel>();

            using var connection = _factory.CreateConnection();
            await connection.OpenAsync();

            const string providerSql = @"
        SELECT
            p.ProviderID,
            u.FullName AS ProviderName,
            ISNULL((
                SELECT STRING_AGG(c.CategoryName, ', ')
                FROM ProviderSkills ps
                INNER JOIN Category c ON ps.CategoryID = c.CategoryID
                WHERE ps.ProviderID = p.ProviderID
            ), '') AS CategoryNames
        FROM Provider p
        INNER JOIN [Users] u ON p.UserID = u.UserID
        WHERE u.IsActive = 1
        ORDER BY u.FullName;";

            using (var command = new SqlCommand(providerSql, connection))
            using (var reader = await command.ExecuteReaderAsync())
            {
                while (await reader.ReadAsync())
                {
                    result.Add(new ProviderAvailabilityViewModel
                    {
                        ProviderID = reader.GetInt32(
                            reader.GetOrdinal("ProviderID")),

                        ProviderName = reader.GetString(
                            reader.GetOrdinal("ProviderName")),

                        CategoryNames = reader.GetString(
                            reader.GetOrdinal("CategoryNames")),

                        WorkingDays = "Monday - Friday"
                    });
                }
            }

            foreach (var provider in result)
            {
                // Get the provider's schedule for the selected weekday.
                const string scheduleSql = @"
            SELECT TOP 1 StartTime, EndTime, IsAvailable
            FROM ProviderAvailability
            WHERE ProviderID = @ProviderID
              AND DayOfWeek = @DayOfWeek;";

                bool hasSchedule = false;
                bool scheduleEnabled = false;
                TimeSpan startTime = TimeSpan.FromHours(7);
                TimeSpan endTime = TimeSpan.FromHours(17);

                using (var command = new SqlCommand(scheduleSql, connection))
                {
                    command.Parameters.AddWithValue("@ProviderID", provider.ProviderID);
                    command.Parameters.AddWithValue("@DayOfWeek", dayOfWeek);

                    using var reader = await command.ExecuteReaderAsync();

                    if (await reader.ReadAsync())
                    {
                        hasSchedule = true;
                        startTime = reader.GetTimeSpan(
                            reader.GetOrdinal("StartTime"));
                        endTime = reader.GetTimeSpan(
                            reader.GetOrdinal("EndTime"));
                        scheduleEnabled = reader.GetBoolean(
                            reader.GetOrdinal("IsAvailable"));
                    }
                }

                provider.StartTime = startTime;
                provider.EndTime = endTime;

                // Check approved leave on the selected date.
                const string leaveSql = @"
            SELECT COUNT(1)
            FROM ProviderLeaveRequest
            WHERE ProviderID = @ProviderID
              AND Status = 'Approved'
              AND @SelectedDate BETWEEN
                  CAST(StartDate AS date) AND CAST(EndDate AS date);";

                bool onApprovedLeave;

                using (var command = new SqlCommand(leaveSql, connection))
                {
                    command.Parameters.AddWithValue("@ProviderID", provider.ProviderID);
                    command.Parameters.Add("@SelectedDate", SqlDbType.Date).Value =
                        selectedDate;

                    onApprovedLeave = Convert.ToInt32(
                        await command.ExecuteScalarAsync()) > 0;
                }

                // Count assigned jobs for this selected date.
                const string jobsSql = @"
            SELECT COUNT(1)
            FROM BookingAssignment ba
            INNER JOIN BookingService bs
                ON ba.BookingServiceID = bs.BookingServiceID
            INNER JOIN Booking b
                ON bs.BookingID = b.BookingID
            WHERE ba.ProviderID = @ProviderID
              AND CAST(b.ScheduledDate AS date) = @SelectedDate
              AND ba.Status IN ('Assigned', 'Started', 'In Progress');";

                using (var command = new SqlCommand(jobsSql, connection))
                {
                    command.Parameters.AddWithValue("@ProviderID", provider.ProviderID);
                    command.Parameters.Add("@SelectedDate", SqlDbType.Date).Value =
                        selectedDate;

                    provider.AssignedJobs = Convert.ToInt32(
                        await command.ExecuteScalarAsync());
                }

                // Get occupied one-hour slots for this provider and date.
                const string bookedSql = @"
            SELECT DISTINCT CAST(b.ScheduledTime AS time)
            FROM BookingAssignment ba
            INNER JOIN BookingService bs
                ON ba.BookingServiceID = bs.BookingServiceID
            INNER JOIN Booking b
                ON bs.BookingID = b.BookingID
            WHERE ba.ProviderID = @ProviderID
              AND CAST(b.ScheduledDate AS date) = @SelectedDate
              AND ba.Status IN ('Assigned', 'Started', 'In Progress');";

                var bookedTimes = new HashSet<TimeSpan>();

                using (var command = new SqlCommand(bookedSql, connection))
                {
                    command.Parameters.AddWithValue("@ProviderID", provider.ProviderID);
                    command.Parameters.Add("@SelectedDate", SqlDbType.Date).Value =
                        selectedDate;

                    using var reader = await command.ExecuteReaderAsync();

                    while (await reader.ReadAsync())
                    {
                        bookedTimes.Add(reader.GetTimeSpan(0));
                    }
                }

                // Count available one-hour slots, excluding lunch.
                int availableSlots = 0;

                var workingSlots = new[]
                {
            TimeSpan.FromHours(7),
            TimeSpan.FromHours(8),
            TimeSpan.FromHours(9),
            TimeSpan.FromHours(10),
            TimeSpan.FromHours(12),
            TimeSpan.FromHours(13),
            TimeSpan.FromHours(14),
            TimeSpan.FromHours(15),
            TimeSpan.FromHours(16)
        };

                foreach (var slot in workingSlots)
                {
                    if (slot >= startTime &&
                        slot.Add(TimeSpan.FromHours(1)) <= endTime &&
                        !bookedTimes.Contains(slot))
                    {
                        availableSlots++;
                    }
                }

                bool isWorkingDay = dayOfWeek >= 1 && dayOfWeek <= 5;

                provider.RemainingAvailableHours = availableSlots;
                provider.TotalWorkingSlots = 9;
                provider.IsOnApprovedLeave = onApprovedLeave;
                provider.SelectedDate = selectedDate;
                provider.IsAvailable =
                    isWorkingDay &&
                    hasSchedule &&
                    scheduleEnabled &&
                    !onApprovedLeave &&
                    availableSlots > 0;

                provider.AvailabilityStatus = provider.IsAvailable
                    ? "Available"
                    : "Unavailable";

                                provider.AvailabilityReason = onApprovedLeave
                                    ? "Approved Leave"
                                    : !isWorkingDay
                                        ? "Non-working Day"
                                        : !hasSchedule
                                            ? "No Working Schedule"
                                            : !scheduleEnabled
                                                ? "Schedule Disabled"
                                                : availableSlots == 0
                                                    ? "Fully Booked"
                                                    : string.Empty;
            }

            return View(result);
        }


        public async Task<IActionResult> DailySchedule(int providerId, DateTime? date)
        {
            if (providerId <= 0)
                return NotFound();

            DateTime selectedDate = (date ?? DateTime.Today).Date;

            var model = new ProviderDailyScheduleViewModel
            {
                ProviderID = providerId,
                SelectedDate = selectedDate
            };

            using var connection = _factory.CreateConnection();
            await connection.OpenAsync();

            // 1. Get provider name
            const string providerSql = @"
        SELECT u.FullName
        FROM Provider p
        INNER JOIN [Users] u ON p.UserID = u.UserID
        WHERE p.ProviderID = @ProviderID
          AND u.IsActive = 1;";

            using (var command = new SqlCommand(providerSql, connection))
            {
                command.Parameters.AddWithValue("@ProviderID", providerId);

                var providerName = await command.ExecuteScalarAsync();

                if (providerName == null || providerName == DBNull.Value)
                    return NotFound();

                model.ProviderName = providerName.ToString()!;
            }

            // 2. Check approved leave
            const string leaveSql = @"
        SELECT COUNT(1)
        FROM ProviderLeaveRequest
        WHERE ProviderID = @ProviderID
          AND Status = 'Approved'
          AND @SelectedDate BETWEEN
              CAST(StartDate AS date) AND CAST(EndDate AS date);";

            using (var command = new SqlCommand(leaveSql, connection))
            {
                command.Parameters.AddWithValue("@ProviderID", providerId);
                command.Parameters.Add("@SelectedDate",
                    System.Data.SqlDbType.Date).Value = selectedDate;

                model.IsOnApprovedLeave =
                    Convert.ToInt32(await command.ExecuteScalarAsync()) > 0;
            }

            // 3. Get the provider's working schedule for this weekday
            int dayOfWeek = selectedDate.DayOfWeek == DayOfWeek.Sunday
                ? 7
                : (int)selectedDate.DayOfWeek;

            TimeSpan startTime = TimeSpan.FromHours(7);
            TimeSpan endTime = TimeSpan.FromHours(17);
            bool hasSchedule = false;
            bool scheduleEnabled = false;

            const string scheduleSql = @"
        SELECT TOP 1 StartTime, EndTime, IsAvailable
        FROM ProviderAvailability
        WHERE ProviderID = @ProviderID
          AND DayOfWeek = @DayOfWeek;";

            using (var command = new SqlCommand(scheduleSql, connection))
            {
                command.Parameters.AddWithValue("@ProviderID", providerId);
                command.Parameters.AddWithValue("@DayOfWeek", dayOfWeek);

                using var reader = await command.ExecuteReaderAsync();

                if (await reader.ReadAsync())
                {
                    hasSchedule = true;
                    startTime = reader.GetTimeSpan(0);
                    endTime = reader.GetTimeSpan(1);
                    scheduleEnabled = reader.GetBoolean(2);
                }
            }

            // 4. Load booked start times
            var bookedTimes = new HashSet<TimeSpan>();

            const string bookedSql = @"
        SELECT DISTINCT CAST(b.ScheduledTime AS time)
        FROM BookingAssignment ba
        INNER JOIN BookingService bs
            ON ba.BookingServiceID = bs.BookingServiceID
        INNER JOIN Booking b
            ON bs.BookingID = b.BookingID
        WHERE ba.ProviderID = @ProviderID
          AND CAST(b.ScheduledDate AS date) = @SelectedDate
          AND ba.Status IN ('Assigned', 'Started', 'In Progress');";

            using (var command = new SqlCommand(bookedSql, connection))
            {
                command.Parameters.AddWithValue("@ProviderID", providerId);
                command.Parameters.Add("@SelectedDate",
                    System.Data.SqlDbType.Date).Value = selectedDate;

                using var reader = await command.ExecuteReaderAsync();

                while (await reader.ReadAsync())
                {
                    bookedTimes.Add(reader.GetTimeSpan(0));
                }
            }

            // 5. Build the nine one-hour booking slots
            var workingSlots = new[]
            {
        TimeSpan.FromHours(7),
        TimeSpan.FromHours(8),
        TimeSpan.FromHours(9),
        TimeSpan.FromHours(10),
        TimeSpan.FromHours(12),
        TimeSpan.FromHours(13),
        TimeSpan.FromHours(14),
        TimeSpan.FromHours(15),
        TimeSpan.FromHours(16)
    };

            foreach (var slot in workingSlots)
            {
                string status;

                if (model.IsOnApprovedLeave)
                {
                    status = "Unavailable";
                }
                else if (dayOfWeek < 1 || dayOfWeek > 5 ||
                         !hasSchedule || !scheduleEnabled ||
                         slot < startTime ||
                         slot.Add(TimeSpan.FromHours(1)) > endTime)
                {
                    status = "Unavailable";
                }
                else if (bookedTimes.Contains(slot))
                {
                    status = "Booked";
                }
                else
                {
                    status = "Available";
                }

                model.Slots.Add(new ProviderDailySlotViewModel
                {
                    StartTime = slot,
                    EndTime = slot.Add(TimeSpan.FromHours(1)),
                    Status = status
                });
            }

            // 6. Insert lunch break
            model.Slots.Insert(4, new ProviderDailySlotViewModel
            {
                StartTime = TimeSpan.FromHours(11),
                EndTime = TimeSpan.FromHours(12),
                Status = "Lunch Break"
            });

            return View(model);
        }


        // CREATE - GET
        public async Task<IActionResult> Create()
        {
            await LoadProvidersAsync();
            return View();
        }

        // CREATE - POST
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            ProviderAvailability availability)
        {
            using var connection = _factory.CreateConnection();
            await connection.OpenAsync();

            if (availability.SelectedDays == null ||
               !availability.SelectedDays.Any())
            {
                ModelState.AddModelError(
                    "SelectedDays",
                    "Please select at least one working day.");
            }

            if (availability.SelectedDays != null &&
                availability.SelectedDays.Any(d => d < 1 || d > 5))
            {
                ModelState.AddModelError(
                    "SelectedDays",
                    "Invalid working day selected.");
            }

            if (!await ProviderExistsAsync(connection, availability.ProviderID))
            {
                ModelState.AddModelError(
                    "ProviderID",
                    "Please select a valid provider.");
            }

            if (availability.EndTime <= availability.StartTime)
            {
                ModelState.AddModelError(
                    "EndTime",
                    "End time must be later than start time.");
            }

            if (ModelState.IsValid)
            {
                string sql = @"
                    INSERT INTO ProviderAvailability
                    (
                        ProviderID,
                        DayOfWeek,
                        StartTime,
                        EndTime,
                        IsAvailable
                    )
                    VALUES
                    (
                        @ProviderID,
                        @DayOfWeek,
                        @StartTime,
                        @EndTime,
                        @IsAvailable
                    )";

                foreach (var day in availability.SelectedDays.Distinct())
                {
                    using var command = new SqlCommand(sql, connection);

                    command.Parameters.AddWithValue(
                        "@ProviderID", availability.ProviderID);

                    command.Parameters.AddWithValue(
                        "@DayOfWeek", day);

                    command.Parameters.AddWithValue(
                        "@StartTime", availability.StartTime);

                    command.Parameters.AddWithValue(
                        "@EndTime", availability.EndTime);

                    command.Parameters.AddWithValue(
                        "@IsAvailable", availability.IsAvailable);

                    await command.ExecuteNonQueryAsync();
                }

                TempData["Success"] =
                    "Provider schedule added successfully.";

                return RedirectToAction(nameof(Index));
            }

            await LoadProvidersAsync(availability.ProviderID);
            return View(availability);
        }

       

        // DELETE - GET
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
                return NotFound();

            using var connection = _factory.CreateConnection();
            await connection.OpenAsync();

            string sql = @"
                SELECT
                    a.AvailabilityID,
                    a.ProviderID,
                    a.DayOfWeek,
                    a.StartTime,
                    a.EndTime,
                    a.IsAvailable,
                    u.FullName
                FROM ProviderAvailability a
                INNER JOIN Provider p
                    ON a.ProviderID = p.ProviderID
                INNER JOIN [Users] u
                    ON p.UserID = u.UserID
                WHERE a.AvailabilityID = @ID";

            using var command = new SqlCommand(sql, connection);
            command.Parameters.AddWithValue("@ID", id.Value);

            using var reader = await command.ExecuteReaderAsync();

            if (!await reader.ReadAsync())
                return NotFound();

            var availability = new ProviderAvailability
            {
                AvailabilityID = reader.GetInt32(
                    reader.GetOrdinal("AvailabilityID")),

                ProviderID = reader.GetInt32(
                    reader.GetOrdinal("ProviderID")),

                DayOfWeek = reader.GetByte(
                    reader.GetOrdinal("DayOfWeek")),

                StartTime = reader.GetTimeSpan(
                    reader.GetOrdinal("StartTime")),

                EndTime = reader.GetTimeSpan(
                    reader.GetOrdinal("EndTime")),

                IsAvailable = reader.GetBoolean(
                    reader.GetOrdinal("IsAvailable")),

                Provider = new Provider
                {
                    ProviderID = reader.GetInt32(
                        reader.GetOrdinal("ProviderID")),

                    User = new User
                    {
                        FullName = reader.GetString(
                            reader.GetOrdinal("FullName"))
                    }
                }
            };

            return View(availability);
        }

        // DELETE - POST
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            using var connection = _factory.CreateConnection();
            await connection.OpenAsync();

            string sql = @"
                DELETE FROM ProviderAvailability
                WHERE AvailabilityID = @ID";

            using var command = new SqlCommand(sql, connection);
            command.Parameters.AddWithValue("@ID", id);

            int rows = await command.ExecuteNonQueryAsync();

            if (rows > 0)
            {
                TempData["Success"] =
                    "Provider schedule deleted successfully.";
            }

            return RedirectToAction(nameof(Index));
        }

        // LOAD PROVIDER DROPDOWN
        private async Task LoadProvidersAsync(
            int? selectedProviderId = null)
        {
            var providers = new List<SelectListItem>();

            using var connection = _factory.CreateConnection();
            await connection.OpenAsync();

            string sql = @"
                SELECT
                    p.ProviderID,
                    u.FullName
                FROM Provider p
                INNER JOIN [Users] u
                    ON p.UserID = u.UserID
                ORDER BY u.FullName";

            using var command = new SqlCommand(sql, connection);
            using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                int providerId = reader.GetInt32(
                    reader.GetOrdinal("ProviderID"));

                providers.Add(new SelectListItem
                {
                    Value = providerId.ToString(),

                    Text = reader.GetString(
                        reader.GetOrdinal("FullName")),

                    Selected = providerId == selectedProviderId
                });
            }

            ViewBag.ProviderList = providers;
        }

        // EDIT - GET
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
                return NotFound();

            using var connection = _factory.CreateConnection();
            await connection.OpenAsync();

            string sql = @"
        SELECT
            p.ProviderID,
            u.FullName,
            ISNULL(MIN(a.StartTime), CAST('07:00' AS TIME)) AS StartTime,
            ISNULL(MAX(a.EndTime), CAST('17:00' AS TIME)) AS EndTime,
            ISNULL(MIN(CAST(a.IsAvailable AS INT)), 1) AS IsAvailable
        FROM Provider p
        INNER JOIN [Users] u ON p.UserID = u.UserID
        LEFT JOIN ProviderAvailability a
            ON p.ProviderID = a.ProviderID
            AND a.DayOfWeek BETWEEN 1 AND 5
        WHERE p.ProviderID = @ProviderID
        GROUP BY p.ProviderID, u.FullName";

            using var command = new SqlCommand(sql, connection);
            command.Parameters.AddWithValue("@ProviderID", id.Value);

            using var reader = await command.ExecuteReaderAsync();

            if (!await reader.ReadAsync())
                return NotFound();

            var availability = new ProviderAvailability
            {
                ProviderID = reader.GetInt32(reader.GetOrdinal("ProviderID")),
                StartTime = reader.GetTimeSpan(reader.GetOrdinal("StartTime")),
                EndTime = reader.GetTimeSpan(reader.GetOrdinal("EndTime")),
                IsAvailable = Convert.ToBoolean(
                    reader.GetInt32(reader.GetOrdinal("IsAvailable")))
            };

            availability.SelectedDays = new List<byte> { 1, 2, 3, 4, 5 };

            ViewBag.ProviderName = reader.GetString(
                reader.GetOrdinal("FullName"));

            return View(availability);
        }

        // EDIT - POST
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            int id,
            ProviderAvailability availability)
        {
            if (id != availability.ProviderID)
                return NotFound();

            using var connection = _factory.CreateConnection();
            await connection.OpenAsync();

            if (availability.SelectedDays == null ||
                !availability.SelectedDays.Any())
            {
                ModelState.AddModelError(
                    "SelectedDays",
                    "Please select at least one working day.");
            }

            if (availability.SelectedDays != null &&
                availability.SelectedDays.Any(d => d < 1 || d > 5))
            {
                ModelState.AddModelError(
                    "SelectedDays",
                    "Invalid working day selected.");
            }

            if (availability.EndTime <= availability.StartTime)
            {
                ModelState.AddModelError(
                    "EndTime",
                    "End time must be later than start time.");
            }

            if (!await ProviderExistsAsync(connection, id))
                return NotFound();

            if (!ModelState.IsValid)
            {
                return View(availability);
            }

            using var transaction = connection.BeginTransaction();

            try
            {
                // Remove old Monday-Friday schedules
                string deleteSql = @"
            DELETE FROM ProviderAvailability
            WHERE ProviderID = @ProviderID
              AND DayOfWeek BETWEEN 1 AND 5";

                using (var deleteCommand = new SqlCommand(
                    deleteSql, connection, transaction))
                {
                    deleteCommand.Parameters.AddWithValue("@ProviderID", id);
                    await deleteCommand.ExecuteNonQueryAsync();
                }

                // Insert selected working days
                string insertSql = @"
            INSERT INTO ProviderAvailability
            (ProviderID, DayOfWeek, StartTime, EndTime, IsAvailable)
            VALUES
            (@ProviderID, @DayOfWeek, @StartTime, @EndTime, @IsAvailable)";

                foreach (var day in availability.SelectedDays.Distinct())
                {
                    using var insertCommand = new SqlCommand(
                        insertSql, connection, transaction);

                    insertCommand.Parameters.AddWithValue("@ProviderID", id);
                    insertCommand.Parameters.AddWithValue("@DayOfWeek", day);
                    insertCommand.Parameters.AddWithValue("@StartTime", availability.StartTime);
                    insertCommand.Parameters.AddWithValue("@EndTime", availability.EndTime);
                    insertCommand.Parameters.AddWithValue("@IsAvailable", availability.IsAvailable);

                    await insertCommand.ExecuteNonQueryAsync();
                }

                transaction.Commit();

                TempData["Success"] =
                    "Provider working schedule updated successfully.";

                return RedirectToAction(nameof(Index));
            }
            catch
            {
                transaction.Rollback();
                ModelState.AddModelError("", "Unable to update schedule.");
                return View(availability);
            }
        }

        // VALIDATION
        private void ValidateAvailability(
            ProviderAvailability availability)
        {
            if (availability.DayOfWeek < 1 ||
                availability.DayOfWeek > 7)
            {
                ModelState.AddModelError(
                    "DayOfWeek",
                    "Please select a valid working day.");
            }

            if (availability.EndTime <= availability.StartTime)
            {
                ModelState.AddModelError(
                    "EndTime",
                    "End time must be later than start time.");
            }
        }

        // ADD SQL PARAMETERS
        private static void AddAvailabilityParameters(
            SqlCommand command,
            ProviderAvailability availability)
        {
            command.Parameters.AddWithValue(
                "@ProviderID", availability.ProviderID);

            command.Parameters.AddWithValue(
                "@DayOfWeek", availability.DayOfWeek);

            command.Parameters.AddWithValue(
                "@StartTime", availability.StartTime);

            command.Parameters.AddWithValue(
                "@EndTime", availability.EndTime);

            command.Parameters.AddWithValue(
                "@IsAvailable", availability.IsAvailable);
        }

        // CHECK PROVIDER
        private static async Task<bool> ProviderExistsAsync(
            SqlConnection connection,
            int providerId)
        {
            string sql = @"
                SELECT COUNT(1)
                FROM Provider
                WHERE ProviderID = @ProviderID";

            using var command = new SqlCommand(sql, connection);

            command.Parameters.AddWithValue(
                "@ProviderID", providerId);

            var result = await command.ExecuteScalarAsync();

            return Convert.ToInt32(result) > 0;
        }

        // GET AVAILABILITY USING FACTORY
        private async Task<ProviderAvailability?> GetAvailabilityAsync(
            int id)
        {
            using var connection = _factory.CreateConnection();
            await connection.OpenAsync();

            return await GetAvailabilityAsync(id, connection);
        }

        // GET AVAILABILITY USING EXISTING CONNECTION
        private static async Task<ProviderAvailability?> GetAvailabilityAsync(
            int id,
            SqlConnection connection)
        {
            string sql = @"
                SELECT
                    AvailabilityID,
                    ProviderID,
                    DayOfWeek,
                    StartTime,
                    EndTime,
                    IsAvailable
                FROM ProviderAvailability
                WHERE AvailabilityID = @ID";

            using var command = new SqlCommand(sql, connection);

            command.Parameters.AddWithValue("@ID", id);

            using var reader = await command.ExecuteReaderAsync();

            if (!await reader.ReadAsync())
                return null;

            return new ProviderAvailability
            {
                AvailabilityID = reader.GetInt32(
                    reader.GetOrdinal("AvailabilityID")),

                ProviderID = reader.GetInt32(
                    reader.GetOrdinal("ProviderID")),

                DayOfWeek = reader.GetByte(
                    reader.GetOrdinal("DayOfWeek")),

                StartTime = reader.GetTimeSpan(
                    reader.GetOrdinal("StartTime")),

                EndTime = reader.GetTimeSpan(
                    reader.GetOrdinal("EndTime")),

                IsAvailable = reader.GetBoolean(
                    reader.GetOrdinal("IsAvailable"))
            };
        }
    }
}
