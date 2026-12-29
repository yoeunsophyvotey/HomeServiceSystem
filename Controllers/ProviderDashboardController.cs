
using HomeServiceBooking.Data;
using HomeServiceBooking.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using System.Security.Claims;

namespace HomeServiceBooking.Controllers
{
    [Authorize(Roles = "Provider")]
    public class ProviderDashboardController : Controller
    {
        private readonly DbConnectionFactory _factory;

        public ProviderDashboardController(DbConnectionFactory factory)
        {
            _factory = factory;
        }

        public async Task<IActionResult> Index()
        {
            var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (!int.TryParse(userIdValue, out int userId))
            {
                return Unauthorized();
            }

            var model = new ProviderDashboardViewModel();

            using var connection = _factory.CreateConnection();
            await connection.OpenAsync();

            // 1. Get Provider information using logged-in UserID
            const string providerSql = @"
                SELECT
                    p.ProviderID,
                    u.FullName
                FROM Provider p
                INNER JOIN Users u ON p.UserID = u.UserID
                WHERE p.UserID = @UserID;";

            int providerId;

            using (var command = new SqlCommand(providerSql, (SqlConnection)connection))
            {
                command.Parameters.AddWithValue("@UserID", userId);

                using var reader = await command.ExecuteReaderAsync();

                if (!await reader.ReadAsync())
                {
                    return NotFound("Provider profile was not found.");
                }

                providerId = reader.GetInt32(reader.GetOrdinal("ProviderID"));
                model.ProviderName = reader["FullName"]?.ToString() ?? "";
            }

            // 2. Get dashboard summary
            const string summarySql = @"
                SELECT
                    COUNT(DISTINCT ba.BookingServiceID) AS TodaysJobs,

                    SUM(CASE
                        WHEN LOWER(LTRIM(RTRIM(ISNULL(ba.Status, '')))) = 'in progress'
                        THEN 1 ELSE 0
                    END) AS InProgress,

                    SUM(CASE
                        WHEN LOWER(LTRIM(RTRIM(ISNULL(ba.Status, '')))) = 'completed'
                        THEN 1 ELSE 0
                    END) AS Completed,

                    SUM(CASE
                        WHEN LOWER(LTRIM(RTRIM(ISNULL(ba.Status, '')))) = 'assigned'
                        THEN 1 ELSE 0
                    END) AS PendingJobs

                FROM BookingAssignment ba
                INNER JOIN BookingService bs
                    ON ba.BookingServiceID = bs.BookingServiceID
                INNER JOIN Booking b
                    ON bs.BookingID = b.BookingID
                WHERE ba.ProviderID = @ProviderID;";

            using (var command = new SqlCommand(summarySql, (SqlConnection)connection))
            {
                command.Parameters.AddWithValue("@ProviderID", providerId);

                using var reader = await command.ExecuteReaderAsync();

                if (await reader.ReadAsync())
                {
                    model.TodaysJobs = reader["TodaysJobs"] == DBNull.Value
                        ? 0 : Convert.ToInt32(reader["TodaysJobs"]);

                    model.InProgress = reader["InProgress"] == DBNull.Value
                        ? 0 : Convert.ToInt32(reader["InProgress"]);

                    model.Completed = reader["Completed"] == DBNull.Value
                        ? 0 : Convert.ToInt32(reader["Completed"]);

                    model.PendingJobs = reader["PendingJobs"] == DBNull.Value
                        ? 0 : Convert.ToInt32(reader["PendingJobs"]);
                }
            }

            // 3. Get today's jobs


            const string jobsSql = @"
                SELECT
                    ba.AssignmentID,
                    b.BookingID,
                    bs.BookingServiceID,
                    s.ServiceName,
                    cu.FullName AS CustomerName,
                    b.ScheduledDate,
                    b.ScheduledTime,
                    b.Address,
                    ba.Status
                FROM BookingAssignment ba
                INNER JOIN BookingService bs
                    ON ba.BookingServiceID = bs.BookingServiceID
                INNER JOIN Booking b
                    ON bs.BookingID = b.BookingID
                INNER JOIN Service s
                    ON bs.ServiceID = s.ServiceID
                INNER JOIN Customer c
                    ON b.CustomerID = c.CustomerID
                INNER JOIN Users cu
                    ON c.UserID = cu.UserID
                WHERE ba.ProviderID = @ProviderID
                ORDER BY b.ScheduledDate, b.ScheduledTime;";




            using (var command = new SqlCommand(jobsSql, (SqlConnection)connection))
            {
                command.Parameters.AddWithValue("@ProviderID", providerId);

                using var reader = await command.ExecuteReaderAsync();

                while (await reader.ReadAsync())
                {
                    model.TodaysJobList.Add(new ProviderJobViewModel
                    {
                        AssignmentID = Convert.ToInt32(reader["AssignmentID"]),
                        BookingID = Convert.ToInt32(reader["BookingID"]),
                        BookingServiceID = Convert.ToInt32(reader["BookingServiceID"]),
                        ServiceName = reader["ServiceName"]?.ToString() ?? "",
                        CustomerName = reader["CustomerName"]?.ToString() ?? "",
                        ScheduledDate = Convert.ToDateTime(reader["ScheduledDate"]),
                        ScheduledTime = (TimeSpan)reader["ScheduledTime"],
                        Address = reader["Address"]?.ToString() ?? "",
                        Status = reader["Status"]?.ToString() ?? ""
                    });
                }

            }

            // 4. Get the next upcoming assigned job
            const string upcomingSql = @"
                SELECT TOP 1
                    ba.AssignmentID,
                    b.BookingID,
                    s.ServiceName,
                    cu.FullName AS CustomerName,
                    b.ScheduledDate,
                    b.ScheduledTime,
                    b.Address,
                    ba.Status
                FROM BookingAssignment ba
                INNER JOIN BookingService bs
                    ON ba.BookingServiceID = bs.BookingServiceID
                INNER JOIN Booking b
                    ON bs.BookingID = b.BookingID
                INNER JOIN Service s
                    ON bs.ServiceID = s.ServiceID
                INNER JOIN Customer c
                    ON b.CustomerID = c.CustomerID
                INNER JOIN Users cu
                    ON c.UserID = cu.UserID
                WHERE ba.ProviderID = @ProviderID
                  AND b.ScheduledDate >= CAST(GETDATE() AS date)
                  AND LOWER(LTRIM(RTRIM(ISNULL(ba.Status, '')))) <> 'completed'
                  AND LOWER(LTRIM(RTRIM(ISNULL(ba.Status, '')))) <> 'cancelled'
                ORDER BY b.ScheduledDate, b.ScheduledTime;";

            using (var command = new SqlCommand(upcomingSql, (SqlConnection)connection))
            {
                command.Parameters.AddWithValue("@ProviderID", providerId);

                using var reader = await command.ExecuteReaderAsync();


                if (await reader.ReadAsync())
                {
                    model.UpcomingJob = new ProviderJobViewModel
                    {
                        AssignmentID = Convert.ToInt32(reader["AssignmentID"]),
                        BookingID = Convert.ToInt32(reader["BookingID"]),
                        ServiceName = reader["ServiceName"]?.ToString() ?? "",
                        CustomerName = reader["CustomerName"]?.ToString() ?? "",
                        ScheduledDate = Convert.ToDateTime(reader["ScheduledDate"]),
                        ScheduledTime = (TimeSpan)reader["ScheduledTime"],
                        Address = reader["Address"]?.ToString() ?? "",
                        Status = reader["Status"]?.ToString() ?? ""
                    };
                }
            }

            // Load team members for today's jobs
            foreach (var job in model.TodaysJobList)
            {
                const string teamSql = @"
        SELECT
            p.ProviderID,
            u.FullName,
            u.ProfileImage
        FROM BookingAssignment ba
        INNER JOIN Provider p
            ON ba.ProviderID = p.ProviderID
        INNER JOIN Users u
            ON p.UserID = u.UserID
        WHERE ba.BookingServiceID = @BookingServiceID
        ORDER BY u.FullName;";

                using var teamCommand = new SqlCommand(teamSql, (SqlConnection)connection);

                teamCommand.Parameters.AddWithValue(
                    "@BookingServiceID", job.BookingServiceID);

                using var teamReader = await teamCommand.ExecuteReaderAsync();

                while (await teamReader.ReadAsync())
                {
                    int teamProviderId = Convert.ToInt32(teamReader["ProviderID"]);

                    job.TeamMembers.Add(new ProviderTeamMemberViewModel
                    {
                        ProviderID = teamProviderId,
                        FullName = teamReader["FullName"]?.ToString() ?? "",
                        ProfileImage = teamReader["ProfileImage"] == DBNull.Value
                            ? null
                            : teamReader["ProfileImage"].ToString(),
                        IsCurrentProvider = teamProviderId == providerId
                    });
                }
            }




            // 5. Get provider availability schedule
            const string availabilitySql = @"
                SELECT
                    DayOfWeek,
                    StartTime,
                    EndTime,
                    IsAvailable
                FROM ProviderAvailability
                WHERE ProviderID = @ProviderID
                ORDER BY DayOfWeek;";

            using (var command = new SqlCommand(availabilitySql, (SqlConnection)connection))
            {
                command.Parameters.AddWithValue("@ProviderID", providerId);

                using var reader = await command.ExecuteReaderAsync();

                while (await reader.ReadAsync())
                {
                    byte dayOfWeek = Convert.ToByte(reader["DayOfWeek"]);

                    model.Availability.Add(new ProviderAvailabilityViewModel
                    {
                        DayOfWeek = dayOfWeek,
                        StartTime = (TimeSpan)reader["StartTime"],
                        EndTime = (TimeSpan)reader["EndTime"],
                        IsAvailable = Convert.ToBoolean(reader["IsAvailable"])
                    });
                }

            }


            return View(model);
        }



        // ==========================================
        // PROVIDER PROFILE
        // ==========================================

        [HttpGet]
        public async Task<IActionResult> Profile()
        {
            var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (!int.TryParse(userIdValue, out int userId))
                return Unauthorized();

            User? providerUser = null;

            string? profileImage = null;

            using (var connection = _factory.CreateConnection())
            {
                await connection.OpenAsync();

                const string sql = @"
                    SELECT u.UserID, u.FullName, u.Email, u.Phone,
                           u.Role, u.IsActive, u.CreatedAt,
                           u.ProfileImage
                    FROM [Users] u
                    INNER JOIN Provider p ON p.UserID = u.UserID
                    WHERE u.UserID = @UserID
                      AND u.IsActive = 1;";

                using var command = new SqlCommand(sql, connection);
                command.Parameters.AddWithValue("@UserID", userId);

                using var reader = await command.ExecuteReaderAsync();

                if (await reader.ReadAsync())
                {
                    profileImage = reader["ProfileImage"] == DBNull.Value
                        ? null
                        : reader["ProfileImage"].ToString();
                    providerUser = new User
                    {
                        UserID = Convert.ToInt32(reader["UserID"]),
                        FullName = reader["FullName"].ToString() ?? "",
                        Email = reader["Email"].ToString() ?? "",
                        Phone = reader["Phone"] == DBNull.Value
                            ? null : reader["Phone"].ToString(),
                        Role = reader["Role"].ToString() ?? "Provider",
                        IsActive = Convert.ToBoolean(reader["IsActive"]),
                        CreatedAt = Convert.ToDateTime(reader["CreatedAt"])
                    };
                }
            }

            if (providerUser == null)
                return NotFound("Provider profile not found.");

            var nameParts = providerUser.FullName.Split(
                ' ', 2, StringSplitOptions.RemoveEmptyEntries);

            var model = new AdminProfileViewModel
            {
                UserID = providerUser.UserID,
                FirstName = nameParts.Length > 0 ? nameParts[0] : "",
                LastName = nameParts.Length > 1 ? nameParts[1] : "",
                Email = providerUser.Email,
                Phone = providerUser.Phone,
                Role = providerUser.Role,
                IsActive = providerUser.IsActive,
                CreatedAt = providerUser.CreatedAt,
                ProfileImage = profileImage
            };

            return View("~/Views/Dashboard/Profile.cshtml", model);
        }


        // ==========================================
        // UPDATE PROVIDER PROFILE
        // ==========================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateProfile(
            string firstName, string lastName, string? phone)
        {
            var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (!int.TryParse(userIdValue, out int userId))
                return Unauthorized();

            if (string.IsNullOrWhiteSpace(firstName) ||
                string.IsNullOrWhiteSpace(lastName))
            {
                TempData["ProfileError"] =
                    "First Name and Last Name are required.";

                return RedirectToAction(nameof(Profile));
            }

            using var connection = _factory.CreateConnection();
            await connection.OpenAsync();

            const string sql = @"
                UPDATE u
                SET u.FullName = @FullName,
                    u.Phone = @Phone
                FROM [Users] u
                INNER JOIN Provider p ON p.UserID = u.UserID
                WHERE u.UserID = @UserID
                  AND u.IsActive = 1;";

            using var command = new SqlCommand(sql, connection);

            command.Parameters.AddWithValue(
                "@FullName",
                $"{firstName.Trim()} {lastName.Trim()}");

            command.Parameters.AddWithValue(
                "@Phone",
                string.IsNullOrWhiteSpace(phone)
                    ? DBNull.Value
                    : phone.Trim());

            command.Parameters.AddWithValue("@UserID", userId);

            int rows = await command.ExecuteNonQueryAsync();

            if (rows == 0)
                return NotFound("Provider profile not found.");

            TempData["ProfileSuccess"] =
                "Your profile has been updated successfully.";

            return RedirectToAction(nameof(Profile));
        }


        // ==========================================
        // CHANGE PROVIDER PASSWORD
        // ==========================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangePassword(
            ChangePasswordViewModel model)
        {
            if (!ModelState.IsValid)
            {
                TempData["PasswordError"] =
                    "Please check your password information.";

                return RedirectToAction(nameof(Profile));
            }

            var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (!int.TryParse(userIdValue, out int userId))
                return Unauthorized();

            User? providerUser = null;

            using (var connection = _factory.CreateConnection())
            {
                await connection.OpenAsync();

                const string sql = @"
                    SELECT u.UserID, u.FullName, u.PasswordHash
                    FROM [Users] u
                    INNER JOIN Provider p ON p.UserID = u.UserID
                    WHERE u.UserID = @UserID
                      AND u.IsActive = 1;";

                using var command = new SqlCommand(sql, connection);
                command.Parameters.AddWithValue("@UserID", userId);

                using var reader = await command.ExecuteReaderAsync();

                if (await reader.ReadAsync())
                {
                    providerUser = new User
                    {
                        UserID = Convert.ToInt32(reader["UserID"]),
                        FullName = reader["FullName"].ToString() ?? "",
                        PasswordHash = reader["PasswordHash"].ToString() ?? ""
                    };
                }
            }

            if (providerUser == null)
                return NotFound("Provider account not found.");

            var hasher = new PasswordHasher<User>();

            var result = hasher.VerifyHashedPassword(
                providerUser,
                providerUser.PasswordHash,
                model.CurrentPassword);

            if (result == PasswordVerificationResult.Failed)
            {
                TempData["PasswordError"] =
                    "Current password is incorrect.";

                return RedirectToAction(nameof(Profile));
            }

            var newHash = hasher.HashPassword(
                providerUser, model.NewPassword);

            using (var connection = _factory.CreateConnection())
            {
                await connection.OpenAsync();

                const string updateSql = @"
                    UPDATE u
                    SET u.PasswordHash = @PasswordHash
                    FROM [Users] u
                    INNER JOIN Provider p ON p.UserID = u.UserID
                    WHERE u.UserID = @UserID
                      AND u.IsActive = 1;";

                using var command = new SqlCommand(updateSql, connection);

                command.Parameters.AddWithValue("@PasswordHash", newHash);
                command.Parameters.AddWithValue("@UserID", userId);

                await command.ExecuteNonQueryAsync();
            }

            TempData["PasswordSuccess"] =
                "Password updated successfully.";

            return RedirectToAction(nameof(Profile));
        }


        // ==========================================
        // PROVIDER SETTINGS
        // ==========================================

        [HttpGet]
        public IActionResult Settings()
        {
            return View("~/Views/Dashboard/Settings.cshtml");
        }

    }
}
