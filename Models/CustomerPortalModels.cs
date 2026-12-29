using System.ComponentModel.DataAnnotations;

namespace HomeService.Frontend.Models;

public class ServiceItem
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Category { get; set; } = "";
    public string Description { get; set; } = "";
    public decimal Price { get; set; }
    public double Rating { get; set; }
    public int Reviews { get; set; }
    public string? ImagePath { get; set; }
    public int DurationMinutes { get; set; } = 60;
}


public class CategoryItem
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public string? ImagePath { get; set; }

    // Real number of services in this category
    public int ServiceCount { get; set; }

}


public class HomePageViewModel
{
    public List<CategoryItem> Categories { get; set; } = new();
    public List<ServiceItem> FeaturedServices { get; set; } = new();
}

public class CartLine
{
    public ServiceItem Service { get; set; } = new();
    public int Quantity { get; set; } = 1;
}



public class ContactInput
{
    [Required, StringLength(150)]
    public string Name { get; set; } = "";
    [Required, EmailAddress, StringLength(255)]
    public string Email { get; set; } = "";
    [Required, StringLength(200)]
    public string Subject { get; set; } = "";
    [Required, StringLength(2000)]
    public string Message { get; set; } = "";
}


public class LoginInput
{
    [Required(ErrorMessage = "Please enter your email address.")]
    [EmailAddress(ErrorMessage = "Please enter a valid email address.")]
    [StringLength(255)]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Please enter your password.")]
    public string Password { get; set; } = "";

    public bool RememberMe { get; set; }
}

public class RegisterInput
{
    [Required(ErrorMessage = "Please enter your first name.")]
    [StringLength(50, ErrorMessage = "First name cannot exceed 50 characters.")]
    public string FirstName { get; set; } = "";

    [Required(ErrorMessage = "Please enter your last name.")]
    [StringLength(50, ErrorMessage = "Last name cannot exceed 50 characters.")]
    public string LastName { get; set; } = "";

    [Required(ErrorMessage = "Please enter your email address.")]
    [EmailAddress(ErrorMessage = "Please enter a valid email address.")]
    [StringLength(255)]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Please enter your phone number.")]
    [StringLength(20, ErrorMessage = "Phone number cannot exceed 20 characters.")]
    [RegularExpression(@"^[0-9+\-\s()]+$",
        ErrorMessage = "Please enter a valid phone number.")]
    public string Phone { get; set; } = "";

    [Required(ErrorMessage = "Please create a password.")]
    [StringLength(100, MinimumLength = 8,
        ErrorMessage = "Password must be between 8 and 20 characters.")]
    [RegularExpression(
    @"^(?=.*[0-9])(?=.*[!@#$%^*()_+=.-])[A-Za-z0-9!@#$%^*()_+=.-]{8,}$",
    ErrorMessage = "Password must be at least 8 characters and contain 1 number and 1 allowed symbol. Characters like < > ? & are not allowed.")]

    [DataType(DataType.Password)]
    public string Password { get; set; } = "";

    [Required(ErrorMessage = "Please confirm your password.")]
    [Compare(nameof(Password),
        ErrorMessage = "Passwords do not match.")]
    [DataType(DataType.Password)]
    public string ConfirmPassword { get; set; } = "";
}



public class BookingSummary
{
    public List<CustomerServiceSummary> Services { get; set; } = new();
    public string Id { get; set; } = "";
    public string ServiceName { get; set; } = "";
    public string Status { get; set; } = "";
    public DateTime Date { get; set; }
    public string Address { get; set; } = "";
    public string? Technician { get; set; }

    public List<string?> TechnicianImages { get; set; } = new();
    public decimal Amount { get; set; }
    public string? ImagePath { get; set; }

    // Review information
    public bool HasReview { get; set; }
    public int? ReviewRating { get; set; }
    public string? ReviewComment { get; set; }
    public DateTime? ReviewDate { get; set; }
}


public class CustomerProviderSummary
{
    public string FullName { get; set; } = "";
    public string? ProfileImage { get; set; }
}

public class CustomerServiceSummary
{
    public int BookingServiceID { get; set; }
    public int ServiceID { get; set; }

    public string ServiceName { get; set; } = "";
    public string? ImagePath { get; set; }

    public decimal Price { get; set; }

    public string Status { get; set; } = "Unassigned";

    public string? Technician { get; set; }

    public List<CustomerProviderSummary> AssignedProviders { get; set; } = new();

    public bool HasReview { get; set; }
    public int? ReviewRating { get; set; }
    public string? ReviewComment { get; set; }

    public DateTime? ReviewDate { get; set; }
    public int? PaymentID { get; set; }
    public decimal? PaidAmount { get; set; }
    public string? PaymentMethod { get; set; }
    public DateTime? PaymentDate { get; set; }
}



public class CustomerProfileViewModel
{
    public int UserId { get; set; }
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public string Email { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Address { get; set; } = "";
    public int TotalBookings { get; set; }
    public int CompletedBookings { get; set; }
    public DateTime MemberSince { get; set; }
}
