using System.ComponentModel.DataAnnotations;

namespace MyKicksBuddy.Models.Tracking;

public class TrackingSearchModel
{
    [Required(ErrorMessage = "Nomor resi wajib diisi.")]
    [StringLength(30)]
    [Display(Name = "Nomor Resi")]
    public string OrderCode { get; set; } = string.Empty;

    [Required(ErrorMessage = "Nomor HP wajib diisi.")]
    [StringLength(20)]
    [Display(Name = "Nomor HP")]
    public string Phone { get; set; } = string.Empty;
}
