using System.ComponentModel.DataAnnotations;

namespace PUPaperTracker.Models;

public class LoginViewModel
{
    [Required(ErrorMessage = "Enter your webmail."), Display(Name = "Webmail Account")]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Enter your password."), DataType(DataType.Password)]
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

    // Populated from existing User records for the member chips in the V2 form.
    public List<SelectedMemberViewModel> SelectedMembers { get; set; } = new();
}

public class SelectedMemberViewModel
{
    public string IdNumber { get; set; } = "";
    public string FullName { get; set; } = "";
}

public class StudentProposalGroupViewModel
{
    public List<User> Members { get; set; } = new();
    public int ProposalCount { get; set; }
    public string CoAuthorIds { get; set; } = "";
}

public class PaperCheckerRequest
{
    [Required, StringLength(250)]
    public string Title { get; set; } = "";

    [Required]
    public string Abstract { get; set; } = "";

    public IFormFile? Document { get; set; }
}

public class PaperCheckerResultViewModel
{
    public double OverallPercent => Math.Max(TitlePercent, Math.Max(AbstractPercent, PdfPercent));
    public double TitlePercent { get; set; }
    public double AbstractPercent { get; set; }
    public double PdfPercent { get; set; }
    public double TitleThreshold { get; set; }
    public double AbstractThreshold { get; set; }
    public double PdfThreshold { get; set; }
    public bool TitleFlagged { get; set; }
    public bool AbstractFlagged { get; set; }
    public bool PdfFlagged { get; set; }
    public bool IsFlagged => TitleFlagged || AbstractFlagged || PdfFlagged;
    public List<PaperMatchViewModel> Matches { get; set; } = new();
}

public class PaperMatchViewModel
{
    public string Title { get; set; } = "";
    public double TitlePercent { get; set; }
    public double AbstractPercent { get; set; }
    public double PdfPercent { get; set; }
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

    [Required, StringLength(10000)]
    public string Abstract { get; set; } = "";

    [Display(Name = "Paper (PDF)")]
    public IFormFile? PdfFile { get; set; }
}

// One line of the capstone repository (an archived paper or an approved proposal)
public class RepositoryItem
{
    public int Id { get; set; }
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
    [Required(ErrorMessage = "Enter your webmail."), EmailAddress(ErrorMessage = "Enter a valid webmail."), Display(Name = "Webmail Account")]
    public string Email { get; set; } = "";
}

// V2 Sign Up: exactly three fields
public class SignUpViewModel
{
    [Required(ErrorMessage = "Please enter a valid @iskolarngbayan.pup.edu.ph webmail address"), EmailAddress(ErrorMessage = "Please enter a valid @iskolarngbayan.pup.edu.ph webmail address"), StringLength(256), Display(Name = "Webmail Account")]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Create a password."), StringLength(100, MinimumLength = 8, ErrorMessage = "Password must be at least 8 characters"),
     DataType(DataType.Password), Display(Name = "Create Password")]
    public string Password { get; set; } = "";

    [Required(ErrorMessage = "Passwords do not match"), DataType(DataType.Password),
     Compare("Password", ErrorMessage = "Passwords do not match"), Display(Name = "Confirm Password")]
    public string ConfirmPassword { get; set; } = "";
}

// V2: the 6-digit code from the verification email
public class VerifyOtpViewModel
{
    [Required]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Enter the 6-digit code."), RegularExpression(@"^\d{6}$", ErrorMessage = "Enter the 6-digit code.")]
    public string Code { get; set; } = "";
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
