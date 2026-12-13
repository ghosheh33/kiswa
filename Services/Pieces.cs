namespace Kiswa.Services;

/// <summary>Small helpers for the text a charity types about a piece.</summary>
public static class Pieces
{
    /// <summary>Trims the text and cuts it to the column's length; empty becomes null.</summary>
    public static string? Clean(string? s, int max) => string.IsNullOrWhiteSpace(s) ? null : s.Trim()[..Math.Min(s.Trim().Length, max)];

    /// <summary>A phone number as people type it: digits, spaces, dashes and a leading plus.</summary>
    public static bool IsPhone(string? s) => s is not null && System.Text.RegularExpressions.Regex.IsMatch(s.Trim(), @"^\+?[0-9\s-]{7,20}$") && s.Count(char.IsDigit) >= 7;
}
