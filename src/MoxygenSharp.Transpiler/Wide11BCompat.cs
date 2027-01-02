namespace MoxygenSharp.Transpiler;

internal static class Wide11BCompat
{
    // `merge new Account(Id = x) duplicate;` keeps the constructor with its master operand.
    internal static bool InsideNew(string masked, int start, int at) =>
        string.Equals(masked.Substring(start, at - start).Trim(), "new", StringComparison.OrdinalIgnoreCase);
}
