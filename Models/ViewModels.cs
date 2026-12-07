using System.ComponentModel.DataAnnotations;

namespace PUPaperTracker.Models;

public class LoginViewModel
{
    [Required, Display(Name = "ID number")]
    public string IdNumber { get; set; } = "";

    [Required, DataType(DataType.Password)]
    public string Password { get; set; } = "";
}

public class ChangePasswordViewModel
{
    [Required, DataType(DataType.Password), Display(Name = "Current password")]
    public string CurrentPassword { get; set; } = "";

    [Required, StringLength(100, MinimumLength = 8), DataType(DataType.Password), Display(Name = "New password")]
    public string NewPassword { get; set; } = "";

    [Required, DataType(DataType.Password), Compare("NewPassword", ErrorMessage = "Passwords do not match."), Display(Name = "Confirm new password")]
    public string ConfirmPassword { get; set; } = "";
}

public class SubmitProposalViewModel
{
    [Required, StringLength(250)]
    public string Title { get; set; } = "";

    public string? Abstract { get; set; }

    [Display(Name = "Co-authors (ID numbers)")]
    public string? CoAuthorIds { get; set; }

    [Display(Name = "Adviser / Panelist")]
    public int FacultyId { get; set; }

    [Display(Name = "Proposal (PDF)")]
    public IFormFile? PdfFile { get; set; }
}

public class TitleCheckViewModel
{
    [Required, StringLength(250), Display(Name = "Proposed title")]
    public string Title { get; set; } = "";

    public List<SimilarityMatch>? Matches { get; set; }
    public double Threshold { get; set; }
}

public class CreateUserViewModel
{
    [Required, Display(Name = "ID number")]
    public string IdNumber { get; set; } = "";

    [Required, StringLength(50), Display(Name = "First name")]
    public string FirstName { get; set; } = "";

    [StringLength(50), Display(Name = "Last name (optional)")]
    public string? LastName { get; set; }

    [Required, EmailAddress, StringLength(256)]
    public string Email { get; set; } = "";

    [Required, StringLength(100, MinimumLength = 6), DataType(DataType.Password), Display(Name = "Temporary password")]
    public string Password { get; set; } = "";

    public UserRole Role { get; set; }
}

public class ArchiveViewModel
{
    [Required, StringLength(250)]
    public string Title { get; set; } = "";

    [Required, StringLength(250)]
    public string Authors { get; set; } = "";

    [Range(1990, 2100)]
    public int Year { get; set; } = DateTime.Now.Year;

    public string? Abstract { get; set; }

    [Display(Name = "Paper (PDF)")]
    public IFormFile? PdfFile { get; set; }
}

// One line of the capstone repository (an archived paper or an approved proposal)
public class RepositoryItem
{
    public string Title { get; set; } = "";
    public string Authors { get; set; } = "";
    public int Year { get; set; }
    public string? Abstract { get; set; }
    public string FileName { get; set; } = "";
    public string Source { get; set; } = "";
}

public class ResetPasswordViewModel
{
    [Required]
    public string Email { get; set; } = "";

    [Required]
    public string Token { get; set; } = "";

    [Required, StringLength(100, MinimumLength = 8), DataType(DataType.Password), Display(Name = "New password")]
    public string NewPassword { get; set; } = "";

    [Required, DataType(DataType.Password), Compare("NewPassword", ErrorMessage = "Passwords do not match."), Display(Name = "Confirm new password")]
    public string ConfirmPassword { get; set; } = "";
}

public class ForgotPasswordViewModel
{
    [Required, EmailAddress, Display(Name = "Your email address")]
    public string Email { get; set; } = "";
}

public class ThresholdsViewModel
{
    [Range(1, 100, ErrorMessage = "Enter a number from 1 to 100."), Display(Name = "Research title (%)")]
    public double TitleThreshold { get; set; }

    [Range(1, 100, ErrorMessage = "Enter a number from 1 to 100."), Display(Name = "Abstract (%)")]
    public double AbstractThreshold { get; set; }

    [Range(1, 100, ErrorMessage = "Enter a number from 1 to 100."), Display(Name = "Full manuscript / PDF (%)")]
    public double PdfThreshold { get; set; }
}
