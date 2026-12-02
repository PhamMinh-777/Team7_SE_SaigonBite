using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;

namespace SaigonBite.Models;

public class RegisterCustomerForm : IValidatableObject
{
    [Required, StringLength(100)] public string LoginName { get; set; } = "";
    [Required, StringLength(100)] public string DisplayName { get; set; } = "";
    [Required, StringLength(256, MinimumLength = 8), DataType(DataType.Password)]
    public string Password { get; set; } = "";
    [Required, Compare(nameof(Password)), DataType(DataType.Password)]
    public string ConfirmPassword { get; set; } = "";
    [Required, RegularExpression("^(LOCAL|TOURIST)$")]
    public string CustomerType { get; set; } = "LOCAL";
    public string? Phone { get; set; }
    [StringLength(60)] public string? Nationality { get; set; }
    public string? Passport { get; set; }
    [EmailAddress, StringLength(150)] public string? Email { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (CustomerType == "LOCAL" && !Regex.IsMatch(Phone ?? "", @"\A0[35789][0-9]{8}\z"))
            yield return new("Enter a valid Vietnamese mobile number (10 digits).", [nameof(Phone)]);
        if (CustomerType == "TOURIST")
        {
            if (!Regex.IsMatch(Passport ?? "", @"\A[A-Za-z0-9]{6,9}\z"))
                yield return new("Enter a passport number of 6–9 letters or digits.", [nameof(Passport)]);
            if (string.IsNullOrWhiteSpace(Nationality))
                yield return new("Enter your nationality.", [nameof(Nationality)]);
            if (string.IsNullOrWhiteSpace(Email) || !Regex.IsMatch(Email, @"\A[^@\s]+@[^@\s]+\.[^@\s]+\z"))
                yield return new("Enter your email address.", [nameof(Email)]);
        }
    }
}
