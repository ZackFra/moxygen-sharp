using System.Globalization;
using System.Xml.Linq;

namespace Apex.System;

// Tabular reports evaluated from project report metadata.
public static partial class Reports
{
    public enum ColumnDataType { BOOLEAN_DATA, COMBOBOX_DATA, CURRENCY_DATA, DATETIME_DATA, DATE_DATA, DOUBLE_DATA, EMAIL_DATA, HTML_DATA, ID_DATA, INT_DATA, MULTIPICKLIST_DATA, PERCENT_DATA, PHONE_DATA, PICKLIST_DATA, REFERENCE_DATA, STRING_DATA, TEXTAREA_DATA, TIME_DATA, URL_DATA }
    public enum ColumnSortOrder { ASCENDING, DESCENDING }
    public enum ReportFormat { TABULAR, SUMMARY, MATRIX, MULTI_BLOCK }

    public class ReportCurrency
    {
        public decimal amount { get; set; }
        public string currencyCode { get; set; }
        public decimal getAmount() => amount;
        public string getCurrencyCode() => currencyCode;
    }

    public class DetailColumn
    {
        private string vName;
        public string getName() => vName;
        public string MxName() => getName();
        public void setName(string value) => vName = value;
        private string vLabel;
        public string getLabel() => vLabel;
        public void setLabel(string value) => vLabel = value;
        private ColumnDataType vDataType;
        public ColumnDataType getDataType() => vDataType;
        public void setDataType(ColumnDataType value) => vDataType = value;
    }

    public class ReportExtendedMetadata
    {
        private Map<string, DetailColumn> vDetailColumnInfo = new();
        public Map<string, DetailColumn> getDetailColumnInfo() => vDetailColumnInfo;
        public void setDetailColumnInfo(Map<string, DetailColumn> value) => vDetailColumnInfo = value;
    }

    public class SortColumn
    {
        private string vSortColumn;
        public string getSortColumn() => vSortColumn;
        public void setSortColumn(string value) => vSortColumn = value;
        private ColumnSortOrder vSortOrder;
        public ColumnSortOrder getSortOrder() => vSortOrder;
        public void setSortOrder(ColumnSortOrder value) => vSortOrder = value;
    }

    public class ReportFilter
    {
        public ReportFilter() { }
        public ReportFilter(string column, string op, string value) { vColumn = column; vOperator = op; vValue = value; }
        private string vColumn;
        public string getColumn() => vColumn;
        public void setColumn(string value) => vColumn = value;
        private string vOperator;
        public string getOperator() => vOperator;
        public void setOperator(string value) => vOperator = value;
        private string vValue;
        public string getValue() => vValue;
        public void setValue(string value) => vValue = value;
    }

    public partial class ReportMetadata
    {
        private ID vId;
        public ID getId() => vId;
        public void setId(ID value) => vId = value;
        private string vName;
        public string getName() => vName;
        public string MxName() => getName();
        public void setName(string value) => vName = value;
        private string vDeveloperName;
        public string getDeveloperName() => vDeveloperName;
        public void setDeveloperName(string value) => vDeveloperName = value;
        private string vDescription;
        public string getDescription() => vDescription;
        public void setDescription(string value) => vDescription = value;
        private ReportFormat vReportFormat;
        public ReportFormat getReportFormat() => vReportFormat;
        public void setReportFormat(ReportFormat value) => vReportFormat = value;
        private List<string> vDetailColumns = new();
        public List<string> getDetailColumns() => vDetailColumns;
        public void setDetailColumns(List<string> value) => vDetailColumns = value;
        private List<ReportFilter> vReportFilters = new();
        public List<ReportFilter> getReportFilters() => vReportFilters;
        public void setReportFilters(List<ReportFilter> value) => vReportFilters = value;
        private string vReportBooleanFilter;
        public string getReportBooleanFilter() => vReportBooleanFilter;
        public void setReportBooleanFilter(string value) => vReportBooleanFilter = value;
        private List<SortColumn> vSortBy = new();
        public List<SortColumn> getSortBy() => vSortBy;
        public void setSortBy(List<SortColumn> value) => vSortBy = value;
        private string vScope;
        public string getScope() => vScope;
        public void setScope(string value) => vScope = value;
        private bool vHasDetailRows = true;
        public bool getHasDetailRows() => vHasDetailRows;
        public void setHasDetailRows(bool value) => vHasDetailRows = value;
    }

    public class ReportDescribeResult
    {
        private ReportMetadata vReportMetadata;
        public ReportMetadata getReportMetadata() => vReportMetadata;
        public void setReportMetadata(ReportMetadata value) => vReportMetadata = value;
        private ReportExtendedMetadata vReportExtendedMetadata;
        public ReportExtendedMetadata getReportExtendedMetadata() => vReportExtendedMetadata;
        public void setReportExtendedMetadata(ReportExtendedMetadata value) => vReportExtendedMetadata = value;
    }

    public class ReportDataCell
    {
        private string vLabel;
        public string getLabel() => vLabel;
        public void setLabel(string value) => vLabel = value;
        private object vValue;
        public object getValue() => vValue;
        public void setValue(object value) => vValue = value;
    }

    public class ReportDetailRow
    {
        private List<ReportDataCell> vDataCells = new();
        public List<ReportDataCell> getDataCells() => vDataCells;
        public void setDataCells(List<ReportDataCell> value) => vDataCells = value;
    }

    public class ReportFact
    {
    }

    public class ReportFactWithDetails : ReportFact
    {
        private List<ReportDetailRow> vRows = new();
        public List<ReportDetailRow> getRows() => vRows;
        public void setRows(List<ReportDetailRow> value) => vRows = value;
    }

    public class ReportResults
    {
        private bool vAllData = true;
        public bool getAllData() => vAllData;
        public void setAllData(bool value) => vAllData = value;
        private bool vHasDetailRows;
        public bool getHasDetailRows() => vHasDetailRows;
        public void setHasDetailRows(bool value) => vHasDetailRows = value;
        private Map<string, ReportFact> vFactMap = new();
        public Map<string, ReportFact> getFactMap() => vFactMap;
        public void setFactMap(Map<string, ReportFact> value) => vFactMap = value;
        private ReportMetadata vReportMetadata;
        public ReportMetadata getReportMetadata() => vReportMetadata;
        public void setReportMetadata(ReportMetadata value) => vReportMetadata = value;
        private ReportExtendedMetadata vReportExtendedMetadata;
        public ReportExtendedMetadata getReportExtendedMetadata() => vReportExtendedMetadata;
        public void setReportExtendedMetadata(ReportExtendedMetadata value) => vReportExtendedMetadata = value;
    }

    public static class ReportManager
    {
        public static ReportDescribeResult describeReport(ID reportId)
        {
            var (entry, type) = Find(reportId);
            var x = entry.Xml;
            var md = new ReportMetadata();
            md.setId(reportId);
            md.setName(SetupMetadata.Text(x, "name"));
            md.setDeveloperName(entry.Name);
            md.setDescription(SetupMetadata.Text(x, "description"));
            md.setScope(SetupMetadata.Text(x, "scope")); md.ReadTypeAndDates(x, type);
            md.setReportFormat(Enum.TryParse<ReportFormat>(SetupMetadata.Text(x, "format"), true, out var fmt) ? fmt : ReportFormat.TABULAR);
            md.setDetailColumns(new List<string>(SetupMetadata.All(x, "columns").Select(c => SetupMetadata.Text(c, "field"))));
            var filter = SetupMetadata.All(x, "filter").FirstOrDefault();
            md.setReportBooleanFilter(SetupMetadata.Text(filter, "booleanFilter"));
            foreach (var c in SetupMetadata.All(filter, "criteriaItems"))
                md.getReportFilters().add(new ReportFilter(SetupMetadata.Text(c, "column"), SetupMetadata.Text(c, "operator"), SetupMetadata.Text(c, "value")));
            if (SetupMetadata.Text(x, "sortColumn") is { } sort)
            {
                var s = new SortColumn();
                s.setSortColumn(sort);
                s.setSortOrder(SetupMetadata.Text(x, "sortOrder") == "Desc" ? ColumnSortOrder.DESCENDING : ColumnSortOrder.ASCENDING);
                md.getSortBy().add(s);
            }
            var result = new ReportDescribeResult();
            result.setReportMetadata(md);
            result.setReportExtendedMetadata(Extend(type, md));
            return result;
        }

        public static ReportResults runReport(ID reportId) => runReport(reportId, false);
        public static ReportResults runReport(ID reportId, bool includeDetails) => runReport(reportId, describeReport(reportId).getReportMetadata(), includeDetails);
        public static ReportResults runReport(ID reportId, ReportMetadata md) => runReport(reportId, md, false);

        public static ReportResults runReport(ID reportId, ReportMetadata md, bool includeDetails)
        {
            var (_, type) = Find(reportId);
            var ext = Extend(type, md);
            var fields = md.getDetailColumns().Select(c => FieldOf(type, c)?.getName()).ToList();
            var select = string.Join(", ", fields.Where(f => f != null).Prepend("Id").Distinct(StringComparer.OrdinalIgnoreCase));
            var clauses = (md.getReportFilters() ?? new List<ReportFilter>()).Select(f => Clause(type, f)).ToList();
            var where = string.Join(" AND ", clauses);
            if (!string.IsNullOrWhiteSpace(md.getReportBooleanFilter()))
                where = global::System.Text.RegularExpressions.Regex.Replace(md.getReportBooleanFilter(), @"\d+", m => clauses[int.Parse(m.Value) - 1]);
            var order = string.Join(", ", (md.getSortBy() ?? new List<SortColumn>()).Where(s => FieldOf(type, s.getSortColumn()) != null)
                .Select(s => FieldOf(type, s.getSortColumn()).getName() + (s.getSortOrder() == ColumnSortOrder.DESCENDING ? " DESC" : " ASC")));
            var rows = Database.query($"SELECT {select} FROM {type}" + (where.Length > 0 ? " WHERE " + where : "") + (order.Length > 0 ? " ORDER BY " + order : "")).ToList();
            var fact = new ReportFactWithDetails();
            if (includeDetails)
                foreach (var row in rows.Take(2000))
                {
                    var detail = new ReportDetailRow();
                    for (var i = 0; i < fields.Count; i++)
                    {
                        var value = fields[i] == null ? null : row.get(fields[i]);
                        var cell = new ReportDataCell();
                        cell.setLabel(value == null ? "-" : Convert.ToString(value, CultureInfo.InvariantCulture));
                        if (value != null && ext.getDetailColumnInfo().get(md.getDetailColumns()[i]).getDataType() == ColumnDataType.CURRENCY_DATA)
                            value = new ReportCurrency { amount = Convert.ToDecimal(value, CultureInfo.InvariantCulture) };
                        cell.setValue(value);
                        detail.getDataCells().add(cell);
                    }
                    fact.getRows().add(detail);
                }
            var results = new ReportResults();
            results.setAllData(rows.Count <= 2000);
            results.setHasDetailRows(includeDetails);
            results.setReportMetadata(md);
            results.setReportExtendedMetadata(ext);
            results.getFactMap().put("T!T", fact);
            return results;
        }

        private static (SetupMetadata.Entry, string) Find(ID id)
        {
            var n = 0;
            foreach (var e in SetupMetadata.Of("Report"))
            {
                if (SetupMetadata.IdOf("Report", ++n).ToString() != id?.ToString()) continue;
                var rt = SetupMetadata.Text(e.Xml, "reportType") ?? "";
                var type = rt.StartsWith("CustomEntity$") ? rt.Substring(13) : rt.EndsWith("List") ? rt.Substring(0, rt.Length - 4) : rt;
                if (!SchemaCatalog.Contains(type)) throw new UnsupportedOperationException("Unsupported report type " + rt);
                return (e, SchemaCatalog.GetType(type).getDescribe().getName());
            }
            throw new NoDataFoundException("Report not found: " + id);
        }

        private static DescribeFieldResult FieldOf(string type, string column)
        {
            if (column == null) return null;
            var name = column;
            var dot = name.IndexOf('.');
            if (dot > 0 && string.Equals(name.Substring(0, dot), type, StringComparison.OrdinalIgnoreCase)) name = name.Substring(dot + 1);
            if (string.Equals(name, type + "_ID", StringComparison.OrdinalIgnoreCase)) name = "Id";
            var map = SchemaCatalog.GetType(type).getDescribe().fields.getMap();
            var field = map.get(name) ?? map.get(name.Replace("_", ""));
            return field?.getDescribe();
        }

        private static ReportExtendedMetadata Extend(string type, ReportMetadata md)
        {
            var ext = new ReportExtendedMetadata();
            foreach (var c in md.getDetailColumns())
            {
                var f = FieldOf(type, c);
                var col = new DetailColumn();
                col.setName(c);
                col.setLabel(f?.getLabel() ?? c);
                col.setDataType(f == null ? ColumnDataType.STRING_DATA : f.getType() switch
                {
                    DisplayType.ID or DisplayType.REFERENCE => ColumnDataType.ID_DATA,
                    DisplayType.INTEGER => ColumnDataType.INT_DATA,
                    DisplayType.LONG => ColumnDataType.DOUBLE_DATA,
                    var t => Enum.TryParse<ColumnDataType>(t + "_DATA", out var d) ? d : ColumnDataType.STRING_DATA
                });
                ext.getDetailColumnInfo().put(c, col);
            }
            return ext;
        }

        private static string Clause(string type, ReportFilter filter)
        {
            var f = FieldOf(type, filter.getColumn()) ?? throw new UnsupportedOperationException("Unsupported report column " + filter.getColumn());
            var raw = filter.getValue() ?? "";
            var text = raw.Replace("\\", "\\\\").Replace("'", "\\'");
            var lit = f.getType() is DisplayType.BOOLEAN or DisplayType.INTEGER or DisplayType.DOUBLE or DisplayType.CURRENCY or DisplayType.PERCENT or DisplayType.LONG or DisplayType.DATE or DisplayType.DATETIME && raw.Length > 0 ? raw : raw.Length == 0 ? "null" : "'" + text + "'";
            var n = f.getName();
            return filter.getOperator() switch
            {
                "equals" => $"{n} = {lit}",
                "notEqual" => $"{n} != {lit}",
                "lessThan" => $"{n} < {lit}",
                "greaterThan" => $"{n} > {lit}",
                "lessOrEqual" => $"{n} <= {lit}",
                "greaterOrEqual" => $"{n} >= {lit}",
                "contains" => $"{n} LIKE '%{text}%'",
                "notContain" => $"(NOT {n} LIKE '%{text}%')",
                "startsWith" => $"{n} LIKE '{text}%'",
                var op => throw new UnsupportedOperationException("Unsupported report filter " + op)
            };
        }
    }
}
