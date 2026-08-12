namespace TenderScoreAi.Models;

public class TenderResult
{
    public decimal Score { get; set; }

    public string Category { get; set; } = string.Empty;

    public string Reason { get; set; } = string.Empty;

    public List<string> CompleteItems { get; set; } = new();

    public List<string> MissingItems { get; set; } = new();
}  