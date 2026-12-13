namespace Kiswa.Services;

/// <summary>Small helpers for the text a charity types about a piece.</summary>
public static class Pieces
{
    /// <summary>Trims the text and cuts it to the column's length; empty becomes null.</summary>
    public static string? Clean(string? s, int max) => string.IsNullOrWhiteSpace(s) ? null : s.Trim()[..Math.Min(s.Trim().Length, max)];
}
