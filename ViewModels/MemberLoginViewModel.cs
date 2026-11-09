using System.ComponentModel.DataAnnotations;

namespace Wigo.ViewModels;

public class MemberLoginViewModel
{
    [Required(ErrorMessage = "Vui lòng nhập số điện thoại.")]
    [Phone(ErrorMessage = "Số điện thoại không hợp lệ.")]
    [Display(Name = "Số điện thoại")]
    public string PhoneNumber { get; set; } = string.Empty;

    public bool IsNewUser { get; set; }

    [Display(Name = "Họ và tên")]
    public string? FullName { get; set; }
}