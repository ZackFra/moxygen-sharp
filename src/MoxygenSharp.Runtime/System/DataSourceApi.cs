namespace Apex.System;

public static class DataSource
{
    public enum AuthenticationCapability { ANONYMOUS, BASIC, CERTIFICATE, OAUTH }
    public enum Capability { MULTI_PICKLIST, PICKLIST, QUERY_PAGINATION_SERVER_DRIVEN, QUERY_TOTAL_SIZE, REQUIRE_ENDPOINT, REQUIRE_IDP_ENDPOINT, ROW_CREATE, ROW_DELETE, ROW_QUERY, ROW_UPDATE, SEARCH }
    public enum DataType { BOOLEAN_TYPE, CURRENCY_TYPE, DATETIME_TYPE, EMAIL_TYPE, EXTERNAL_LOOKUP_TYPE, INDIRECT_LOOKUP_TYPE, LONG_TEXT_AREA_TYPE, LOOKUP_TYPE, NUMBER_TYPE, PERCENT_TYPE, PHONE_TYPE, STRING_LONG_TYPE, STRING_SHORT_TYPE, TEXT_AREA_TYPE, URL_TYPE }
    public enum FilterType { AND_, CONTAINS, ENDS_WITH, EQUALS, GREATER_THAN, GREATER_THAN_OR_EQUAL_TO, LESS_THAN, LESS_THAN_OR_EQUAL_TO, LIKE_, NOT_, NOT_EQUALS, OR_, STARTS_WITH }
    public enum IdentityType { ANONYMOUS, NAMED_USER, PER_USER }
    public enum OrderDirection { ASCENDING, DESCENDING }
    public enum QueryAggregation { AVG, COUNT, MAX, MIN, NONE, SUM }
    public enum ReadContext { ENABLED, POST_SYNC, SYNC }

    public class DataSourceException : Exception
    {
        public DataSourceException() { }
        public DataSourceException(string message) : base(message) { }
    }

    public class OAuthTokenExpiredException : Exception
    {
        public OAuthTokenExpiredException() { }
        public OAuthTokenExpiredException(string message) : base(message) { }
    }

    public abstract class Provider
    {
        public abstract List<AuthenticationCapability> getAuthenticationCapabilities();
        public abstract List<Capability> getCapabilities();
        public abstract Connection getConnection(ConnectionParams connectionParams);
    }

    public abstract class Connection
    {
        public abstract List<Table> sync();
        public abstract TableResult query(QueryContext queryContext);
        public virtual List<TableResult> search(SearchContext searchContext) => new();
        public virtual List<DeleteResult> deleteRows(DeleteContext deleteContext) => new();
        public virtual List<UpsertResult> upsertRows(UpsertContext upsertContext) => new();
    }

    public class ConnectionParams
    {
        public string certificateName { get; set; }
        public string endpoint { get; set; }
        public string oauthToken { get; set; }
        public string password { get; set; }
        public IdentityType principalType { get; set; }
        public string protocol { get; set; }
        public string repository { get; set; }
        public string username { get; set; }
    }

    public class Column
    {
        public int? decimalPlaces { get; set; }
        public string description { get; set; }
        public bool filterable { get; set; } = true;
        public bool isPicklistAlphabeticallySorted { get; set; }
        public bool isPicklistRestricted { get; set; }
        public string label { get; set; }
        public int? length { get; set; }
        public string name { get; set; }
        public List<Map<string, string>> picklistValues { get; set; }
        public string referenceTargetField { get; set; }
        public string referenceTo { get; set; }
        public bool sortable { get; set; } = true;
        public DataType type { get; set; }

        private static Column Make(string name, DataType type, int? length = null, int? places = null) => new() { name = name, label = name, type = type, length = length, decimalPlaces = places };
        public static Column get(string name, string label, string description, bool isSortable, bool isFilterable, DataType type, int length) => get(name, label, description, isSortable, isFilterable, type, length, 0, null, null);
        public static Column get(string name, string label, string description, bool isSortable, bool isFilterable, DataType type, int length, int decimalPlaces) => get(name, label, description, isSortable, isFilterable, type, length, decimalPlaces, null, null);
        public static Column get(string name, string label, string description, bool isSortable, bool isFilterable, DataType type, int length, int decimalPlaces, string referenceTo, string referenceTargetField) =>
            new() { name = name, label = label, description = description, sortable = isSortable, filterable = isFilterable, type = type, length = length, decimalPlaces = decimalPlaces, referenceTo = referenceTo, referenceTargetField = referenceTargetField };
        public static Column boolean(string name) => Make(name, DataType.BOOLEAN_TYPE);
        public static Column currency(string name, int length, int decimalPlaces) => Make(name, DataType.CURRENCY_TYPE, length, decimalPlaces);
        public static Column externalLookup(string name, string domain) { var c = Make(name, DataType.EXTERNAL_LOOKUP_TYPE, 255); c.referenceTo = domain; return c; }
        public static Column indirectLookup(string name, string domain, string targetField) { var c = Make(name, DataType.INDIRECT_LOOKUP_TYPE, 255); c.referenceTo = domain; c.referenceTargetField = targetField; return c; }
        public static Column integer(string name, int length) => Make(name, DataType.NUMBER_TYPE, length, 0);
        public static Column lookup(string name, string domain) { var c = Make(name, DataType.LOOKUP_TYPE, 18); c.referenceTo = domain; return c; }
        public static Column number(string name, int length, int decimalPlaces) => Make(name, DataType.NUMBER_TYPE, length, decimalPlaces);
        public static Column text(string name) => text(name, 255);
        public static Column text(string name, int length) => Make(name, DataType.STRING_SHORT_TYPE, length);
        public static Column text(string name, string label, int length) { var c = text(name, length); c.label = label; return c; }
        public static Column textarea(string name) => Make(name, DataType.STRING_LONG_TYPE, 32000);
        public static Column url(string name) => url(name, 1000);
        public static Column url(string name, int length) => Make(name, DataType.URL_TYPE, length);
    }

    public class Table
    {
        public List<Column> columns { get; set; } = new();
        public string description { get; set; }
        public string labelPlural { get; set; }
        public string labelSingular { get; set; }
        public string name { get; set; }
        public string nameColumn { get; set; }
        public static Table get(string name, List<Column> columns) => get(name, null, columns);
        public static Table get(string name, string nameColumn, List<Column> columns) => get(name, name, name, null, nameColumn, columns);
        public static Table get(string name, string labelSingular, string labelPlural, string description, string nameColumn, List<Column> columns) =>
            new() { name = name, labelSingular = labelSingular, labelPlural = labelPlural, description = description, nameColumn = nameColumn, columns = columns };
    }

    public class ColumnSelection
    {
        public QueryAggregation aggregation { get; set; } = QueryAggregation.NONE;
        public string columnName { get; set; }
        public string tableName { get; set; }
    }

    public class Filter
    {
        public string columnName { get; set; }
        public object columnValue { get; set; }
        public List<Filter> subfilters { get; set; }
        public string tableName { get; set; }
        public FilterType type { get; set; }
    }

    public class Order
    {
        public string columnName { get; set; }
        public OrderDirection direction { get; set; } = OrderDirection.ASCENDING;
        public string tableName { get; set; }
        public static Order get(string tableName, string columnName, OrderDirection direction) => new() { tableName = tableName, columnName = columnName, direction = direction };
    }

    public class TableSelection
    {
        public List<ColumnSelection> columnsSelected { get; set; } = new();
        public Filter filter { get; set; }
        public List<Order> order { get; set; } = new();
        public string tableSelected { get; set; }
    }

    public class QueryContext
    {
        public int maxResults { get; set; }
        public string metadata { get; set; }
        public int offset { get; set; }
        public string queryMoreToken { get; set; }
        public TableSelection tableSelection { get; set; }
    }

    public class SearchContext
    {
        public int maxResults { get; set; }
        public string metadata { get; set; }
        public int offset { get; set; }
        public string searchPhrase { get; set; }
        public List<TableSelection> tableSelections { get; set; } = new();
    }

    public class DeleteContext
    {
        public List<string> externalIds { get; set; } = new();
        public string tableSelected { get; set; }
    }

    public class UpsertContext
    {
        public List<Map<string, object>> rows { get; set; } = new();
        public string tableSelected { get; set; }
    }

    public class DeleteResult
    {
        public string errorMessage { get; set; }
        public string externalId { get; set; }
        public bool success { get; set; }
        public static DeleteResult success_(string externalId) => new() { success = true, externalId = externalId };
        public static DeleteResult failure(string externalId, string errorMessage) => new() { externalId = externalId, errorMessage = errorMessage };
    }

    public class UpsertResult
    {
        public string errorMessage { get; set; }
        public string externalId { get; set; }
        public bool success { get; set; }
        public static UpsertResult success_(string externalId) => new() { success = true, externalId = externalId };
        public static UpsertResult failure(string externalId, string errorMessage) => new() { externalId = externalId, errorMessage = errorMessage };
    }

    public class TableResult
    {
        public string errorMessage { get; set; }
        public string queryMoreToken { get; set; }
        public List<Map<string, object>> rows { get; set; } = new();
        public bool success { get; set; }
        public string tableName { get; set; }
        public int totalSize { get; set; }
        public static TableResult error(string errorMessage) => new() { errorMessage = errorMessage };
        public static TableResult get(QueryContext c, List<Map<string, object>> rows) => get(c?.tableSelection, rows);
        public static TableResult get(TableSelection s, List<Map<string, object>> rows) => get(true, null, s?.tableSelected, rows);
        public static TableResult get(bool success, string errorMessage, string tableName, List<Map<string, object>> rows) => get(success, errorMessage, tableName, rows, rows?.Count ?? 0);
        public static TableResult get(bool success, string errorMessage, string tableName, List<Map<string, object>> rows, int totalSize) =>
            new() { success = success, errorMessage = errorMessage, tableName = tableName, rows = rows, totalSize = totalSize };
    }

    public static class QueryUtils
    {
        public static List<Map<string, object>> process(QueryContext c, List<Map<string, object>> rows)
        {
            var result = sort(c?.tableSelection?.order, filter(c?.tableSelection?.filter, rows));
            IEnumerable<Map<string, object>> page = result.Skip(c?.offset ?? 0);
            if (c != null && c.maxResults > 0) page = page.Take(c.maxResults);
            return new List<Map<string, object>>(page);
        }

        public static List<Map<string, object>> filter(Filter f, List<Map<string, object>> rows) =>
            f == null ? rows : new List<Map<string, object>>(rows.Where(r => Matches(f, r)));

        public static List<Map<string, object>> sort(List<Order> orders, List<Map<string, object>> rows)
        {
            if (orders == null || orders.Count == 0) return rows;
            var list = rows.ToList();
            list.Sort((a, b) =>
            {
                foreach (var o in orders)
                {
                    var d = Compare(a.get(o.columnName), b.get(o.columnName));
                    if (d != 0) return o.direction == OrderDirection.DESCENDING ? -d : d;
                }
                return 0;
            });
            return new List<Map<string, object>>(list);
        }

        private static bool Matches(Filter f, Map<string, object> r)
        {
            if (f.type == FilterType.AND_) return f.subfilters == null || f.subfilters.All(s => Matches(s, r));
            if (f.type == FilterType.OR_) return f.subfilters != null && f.subfilters.Any(s => Matches(s, r));
            if (f.type == FilterType.NOT_) return f.subfilters == null || !f.subfilters.All(s => Matches(s, r));
            var v = ApexBoxing.Unbox(r.get(f.columnName));
            var w = ApexBoxing.Unbox(f.columnValue);
            string a = v?.ToString() ?? "", b = w?.ToString() ?? "";
            var d = Compare(v, w);
            return f.type switch
            {
                FilterType.EQUALS => d == 0,
                FilterType.NOT_EQUALS => d != 0,
                FilterType.GREATER_THAN => d > 0,
                FilterType.GREATER_THAN_OR_EQUAL_TO => d >= 0,
                FilterType.LESS_THAN => d < 0,
                FilterType.LESS_THAN_OR_EQUAL_TO => d <= 0,
                FilterType.CONTAINS => a.Contains(b, StringComparison.OrdinalIgnoreCase),
                FilterType.STARTS_WITH => a.StartsWith(b, StringComparison.OrdinalIgnoreCase),
                FilterType.ENDS_WITH => a.EndsWith(b, StringComparison.OrdinalIgnoreCase),
                FilterType.LIKE_ => global::System.Text.RegularExpressions.Regex.IsMatch(a, "^" + global::System.Text.RegularExpressions.Regex.Escape(b).Replace("%", ".*") + "$", global::System.Text.RegularExpressions.RegexOptions.IgnoreCase),
                _ => true
            };
        }

        private static int Compare(object a, object b)
        {
            a = ApexBoxing.Unbox(a); b = ApexBoxing.Unbox(b);
            if (a == null || b == null) return a == null ? (b == null ? 0 : -1) : 1;
            if (a is int or long or double or decimal && b is int or long or double or decimal) return Convert.ToDouble(a).CompareTo(Convert.ToDouble(b));
            return string.Compare(a.ToString(), b.ToString(), StringComparison.OrdinalIgnoreCase);
        }
    }

    public static class SearchUtils
    {
        public static List<TableResult> searchByName(SearchContext searchContext, Connection connection)
        {
            var names = new Dictionary<string, string>();
            foreach (var t in connection.sync()) names[t.name ?? ""] = t.nameColumn;
            var results = new List<TableResult>();
            foreach (var s in searchContext.tableSelections)
            {
                var f = new Filter { columnName = names.GetValueOrDefault(s.tableSelected ?? ""), columnValue = searchContext.searchPhrase, tableName = s.tableSelected, type = FilterType.CONTAINS };
                if (s.filter != null) f = new Filter { type = FilterType.AND_, subfilters = new List<Filter> { s.filter, f } };
                var sel = new TableSelection { columnsSelected = s.columnsSelected, filter = f, order = s.order, tableSelected = s.tableSelected };
                results.add(connection.query(new QueryContext { maxResults = searchContext.maxResults, metadata = searchContext.metadata, offset = searchContext.offset, tableSelection = sel }));
            }
            return results;
        }
    }
}
