namespace FinSight.Web.Components.Shared;

/// <summary>One wedge of a dashboard credit-breakdown pie chart.</summary>
public sealed record CreditPieSlice(string Label, string Color, decimal Value, decimal Fraction, string Path);
