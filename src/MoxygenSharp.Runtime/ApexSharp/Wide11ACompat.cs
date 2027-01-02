namespace Apex.ApexSharp;

public static partial class Search
{
    public partial class SearchResults
    {
        public override string ToString() => Apex.System.Wide11ACompat.Delegate(this, "common.apex.search.SearchResults");
    }

    public partial class SearchResult
    {
        public override string ToString() => Apex.System.Wide11ACompat.Delegate(this, "common.apex.search.SearchResult");
    }
}
