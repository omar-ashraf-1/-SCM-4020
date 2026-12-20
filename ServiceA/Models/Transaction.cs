namespace ServiceA.Models;

public class Transaction
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string TeamId { get; set; } = string.Empty;

    public string CourseId { get; set; } = string.Empty;

    public string ResourceId { get; set; } = string.Empty;

    public int Seats { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}