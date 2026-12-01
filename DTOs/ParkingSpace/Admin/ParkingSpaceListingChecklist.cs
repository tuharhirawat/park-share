namespace ParkMitra_BE.DTOs.ParkingSpace.Admin;

public class AdminChecklistItemDto
{
    public Guid Id { get; set; }
    public string Label { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string Category { get; set; } = string.Empty;
    public bool Mandatory { get; set; }
    public bool Active { get; set; }
    public int Order { get; set; }
}

public class AdminChecklistCreateDto
{
    public string? Label { get; set; }
    public string? Description { get; set; }
    public string? Category { get; set; }
    public bool Mandatory { get; set; } = true;
}

public class AdminChecklistUpdateDto
{
    public string? Description { get; set; }
    public bool? Mandatory { get; set; }
    public bool? Active { get; set; }
}
