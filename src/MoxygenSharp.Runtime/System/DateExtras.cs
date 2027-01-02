namespace Apex.System;

public sealed partial class Date
{
    internal string JavaText() => value.ToString("ddd MMM dd '00:00:00 GMT' ", global::System.Globalization.CultureInfo.InvariantCulture) + RealYear;
    public Date addDays(int? n) => addDays(ApexBoxing.V(n));
    public Date addMonths(int? n) => addMonths(ApexBoxing.V(n));
    public Date addYears(int? n) => addYears(ApexBoxing.V(n));
}

public sealed partial class Time
{
    public Time addHours(int? n) => addHours(ApexBoxing.V(n));
    public Time addMinutes(int? n) => addMinutes(ApexBoxing.V(n));
    public Time addSeconds(int? n) => addSeconds(ApexBoxing.V(n));
    public Time addMilliseconds(int? n) => addMilliseconds(ApexBoxing.V(n));
}

public sealed partial class Datetime
{
    public Datetime addDays(int? n) => addDays(ApexBoxing.V(n));
    public Datetime addHours(int? n) => addHours(ApexBoxing.V(n));
    public Datetime addMinutes(int? n) => addMinutes(ApexBoxing.V(n));
    public Datetime addSeconds(int? n) => addSeconds(ApexBoxing.V(n));
    public Datetime addMonths(int? n) => addMonths(ApexBoxing.V(n));
    public Datetime addYears(int? n) => addYears(ApexBoxing.V(n));
}
