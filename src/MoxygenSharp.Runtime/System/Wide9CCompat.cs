using System.Globalization;

namespace Apex.System
{
    public static class Wide9CCompat
    {
        // SOQL compares numbers by value, whatever their scale.
        public static bool ComparesNumbers(object stored, object operand) => SoqlCompat.Active && IsNumber(stored) && Operand(operand, out _);

        public static bool NumericEquals(object stored, object operand) => Operand(operand, out var other) && Number(stored) == other;

        private static bool Operand(object operand, out decimal other)
        {
            other = 0;
            if (IsNumber(operand)) { other = Number(operand); return true; }
            return operand is string text && decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out other);
        }

        private static bool IsNumber(object v) => v is decimal or int or long or short || v is double d && double.IsFinite(d) && global::System.Math.Abs(d) < 1e27;

        private static decimal Number(object v) => Convert.ToDecimal(v, CultureInfo.InvariantCulture);

        // Dynamic SOQL has to open with SELECT.
        internal static string NotSelect(string query) =>
            global::System.Text.RegularExpressions.Regex.Match(query ?? "", @"^\s*([A-Za-z_]\w*)") is { Success: true } m && !m.Groups[1].Value.Equals("select", StringComparison.OrdinalIgnoreCase) ? m.Groups[1].Value : null;

        // Queried numeric formula results carry the field's scale, so 100 reads as 100.00.
        internal static decimal FormulaScale(decimal number, int scale) =>
            scale is > 0 and <= 28 ? decimal.Parse(number.ToString("F" + scale, CultureInfo.InvariantCulture), NumberStyles.Number, CultureInfo.InvariantCulture) : number;
    }

    public class SearchException : Exception
    {
        public SearchException() { }
        public SearchException(string message) : base(message) { }
        public SearchException(global::System.Exception inner) : base(inner) { }
        public SearchException(string message, global::System.Exception inner) : base(message, inner) { }
    }

    public static partial class RecipesCompat
    {
        // Adding a document to a library through ContentWorkspaceDoc links it there.
        private static void AddToLibrary(SObject row)
        {
            ID doc = Ref(row, "ContentDocumentId"), library = Ref(row, "ContentWorkspaceId");
            if (doc == null || library == null) return;
            Default(row, "IsOwner", Ref(CorpusApiRuntime.Stored(doc), "ParentId") == null);
            LinkFile(doc, library, "I");
        }
    }

    public static partial class SecurityRuntime
    {
        internal sealed partial class Grant
        {
            public bool ViewEventLogs;
        }

        private static void AddEventLogAccess(Grant grant, SObject set, Definition d) =>
            grant.ViewEventLogs |= set.GetStoredField("PermissionsViewEventLogFiles") is true || d?.UserPermissions.Contains("ViewEventLogFiles") == true;

        // Event log files need the View Event Log Files or View All Data permission.
        private static Crud? Wide9Access(Grant grant, string name) =>
            Same(name, "EventLogFile") ? (grant.ViewEventLogs || grant.ViewAllData ? Crud.Read : Crud.None) : Wide11Access(grant, name);
    }
}
