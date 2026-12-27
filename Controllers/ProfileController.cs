
using HomeServiceBooking.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using System.Data;
using System.Security.Claims;

namespace HomeServiceBooking.Controllers;

[Authorize]
public class ProfileController(DbConnectionFactory factory) : Controller
{
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Upload(IFormFile profileImage)
    {
        var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (!int.TryParse(userIdValue, out int userId))
            return Unauthorized();

        if (profileImage == null || profileImage.Length == 0)
        {
            TempData["Notice"] = "Please select an image.";
            return RedirectToAction("Index", "Home");
        }

        const long maxSize = 5 * 1024 * 1024;

        if (profileImage.Length > maxSize)
        {
            TempData["Notice"] = "Image must be smaller than 5 MB.";
            return RedirectToAction("Index", "Home");
        }

        var extension = Path.GetExtension(profileImage.FileName).ToLowerInvariant();

        var allowedExtensions = new[] { ".jpg", ".jpeg", ".png", ".webp" };

        if (!allowedExtensions.Contains(extension))
        {
            TempData["Notice"] = "Only JPG, PNG and WEBP images are allowed.";
            return RedirectToAction("Index", "Home");
        }

        var folder = Path.Combine(
            Directory.GetCurrentDirectory(),
            "wwwroot", "uploads", "profiles");

        Directory.CreateDirectory(folder);

        var fileName = $"{Guid.NewGuid():N}{extension}";
        var filePath = Path.Combine(folder, fileName);
        var imageUrl = $"/uploads/profiles/{fileName}";

        await using var connection = factory.CreateConnection();
        await connection.OpenAsync();

        string? oldImage;

        await using (var getImage = new SqlCommand(
            "SELECT ProfileImage FROM Users WHERE UserID = @UserID",
            connection))
        {
            getImage.Parameters.Add("@UserID", SqlDbType.Int).Value = userId;
            oldImage = (await getImage.ExecuteScalarAsync()) as string;
        }

        try
        {
            await using (var stream = new FileStream(filePath, FileMode.CreateNew))
            {
                await profileImage.CopyToAsync(stream);
            }

            await using var update = new SqlCommand(
                "UPDATE Users SET ProfileImage = @Image WHERE UserID = @UserID",
                connection);

            update.Parameters.Add("@Image", SqlDbType.NVarChar, 500).Value = imageUrl;
            update.Parameters.Add("@UserID", SqlDbType.Int).Value = userId;

            if (await update.ExecuteNonQueryAsync() == 0)
            {
                System.IO.File.Delete(filePath);
                return NotFound();
            }
        }
        catch
        {
            if (System.IO.File.Exists(filePath))
                System.IO.File.Delete(filePath);

            throw;
        }

        // Delete the previous uploaded image after successful update.
        if (!string.IsNullOrWhiteSpace(oldImage) &&
            oldImage.StartsWith("/uploads/profiles/", StringComparison.OrdinalIgnoreCase))
        {
            var oldPath = Path.Combine(
                Directory.GetCurrentDirectory(),
                "wwwroot",
                oldImage.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));

            if (System.IO.File.Exists(oldPath))
                System.IO.File.Delete(oldPath);
        }

        TempData["Notice"] = "Profile image updated successfully.";

        return RedirectToAction("Index", "Home");
    }
}
