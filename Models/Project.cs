namespace Wigo.Models;

using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Wigo.Models.Enums;

public class Project
{
    [Key]
    public int Id { get; set; }

    [Required]
    [StringLength(200)]
    public string Name { get; set; } = string.Empty;

    [StringLength(500)]
    public string? Description { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal Budget { get; set; }

    [Required]
    public ProjectStatus Status { get; set; }

    [Required]
    public DateTime CreatedDate { get; set; }

    [ForeignKey("CreatedByUserId")]
    public string? CreatedByUserId { get; set; }

    public virtual User? CreatedByUser { get; set; }

    public virtual ICollection<Expense> Expenses { get; set; } = new List<Expense>();
    public bool IsArchived { get; set; } = false;
    public DateTime? ArchivedAt { get; set; }
}