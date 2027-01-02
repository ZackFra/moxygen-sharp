namespace Apex.System;

public sealed partial class Date
{
    internal string JavaText() => value.ToString("ddd MMM dd '00:00:00 GMT' ", global::System.Globalization.CultureInfo.InvariantCulture) + RealYear;
    public Date addDays(int? n) => addDays(Wide13AText.Arg(n));
    public Date addMonths(int? n) => addMonths(Wide13AText.Arg(n));
    public Date addYears(int? n) => addYears(Wide13AText.Arg(n));
}

public sealed partial class Time
{
    public Time addHours(int? n) => addHours(Wide13AText.Arg(n));
    public Time addMinutes(int? n) => addMinutes(Wide13AText.Arg(n));
    public Time addSeconds(int? n) => addSeconds(Wide13AText.Arg(n));
    public Time addMilliseconds(int? n) => addMilliseconds(Wide13AText.Arg(n));
}

public sealed partial class Datetime
{
    public Datetime addDays(int? n) => addDays(Wide13AText.Arg(n));
    public Datetime addHours(int? n) => addHours(Wide13AText.Arg(n));
    public Datetime addMinutes(int? n) => addMinutes(Wide13AText.Arg(n));
    public Datetime addSeconds(int? n) => addSeconds(Wide13AText.Arg(n));
    public Datetime addMonths(int? n) => addMonths(Wide13AText.Arg(n));
    public Datetime addYears(int? n) => addYears(Wide13AText.Arg(n));
}
