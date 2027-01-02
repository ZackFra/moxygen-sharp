using global::System.Globalization;
using global::System.Reflection;
using global::System.Text.Json;
using global::System.Text.RegularExpressions;

namespace Apex.System;

public class Pattern
{
    private readonly string source;
    private static readonly global::System.Collections.Concurrent.ConcurrentDictionary<string, Regex> Compiled = new();
    private readonly Regex regex;
    private Regex whole;
    private Regex prefix;
    private readonly int[] order;

    internal int Slot(int index) => order != null && index >= 0 && index < order.Length ? order[index] : index;

    private Pattern(string source)
    {
        this.source = source ?? string.Empty;
        order = Wide15MRegex.GroupOrder(JavaRegexClasses.CodePoints(this.source));
        try { regex = Build(this.source); }
        catch (ArgumentException e) when (Wide5AObject.RegexError(this.source, e) != null) { throw Wide5AObject.RegexError(this.source, e); }
    }

    internal Regex Regex => regex;
    internal static Pattern From(string text) => new(text);

    // Wrapping lets the engine backtrack into later alternatives, so a|ab matches "ab".
    internal Regex Whole => whole ??= Wrap(@"\G(?:" + OrgCCompat.Unquote(source) + @")\z");
    internal Regex Prefix => prefix ??= Wrap(@"\G(?:" + OrgCCompat.Unquote(source) + ")");

    private static Regex Build(string text)
    {
        if (Compiled.Count > 2000)
        {
            Compiled.Clear();
        }

        return Compiled.GetOrAdd(text, key =>
        {
            key = Wide15MRegex.Renumber(Wide15MRegex.Translate(JavaRegexClasses.CodePoints(key)), Wide15MRegex.GroupOrder(JavaRegexClasses.CodePoints(key)));
            key = Wide5CCompat.JavaRegex(Wide8CCompat.Fold(Wide6ECompat.FoldLongS(JavaRegexClasses.Translate(key))));
            try { return new Regex(key); }
            catch (ArgumentException)
            {
                // Java accepts a backslash before any punctuation mark.
                var relaxed = Regex.Replace(key, @"\\([^A-Za-z0-9\s])", m => "_@%!=,;:/~'<>&`\"".Contains(m.Groups[1].Value) ? m.Groups[1].Value : m.Value);
                try { return new Regex(relaxed); }
                catch (ArgumentException e0) { var e = Wide15MRegex.Original(text, e0); throw Wide5AObject.RegexError(text, e) ?? Wide10MCompat.RegexError(text, e) ?? new StringException("Invalid regex: " + e.Message); }
            }
        });
    }

    private Regex Wrap(string text)
    {
        try
        {
            return Build(text);
        }
        catch (global::System.Exception e) when (e is ArgumentException or StringException)
        {
            return regex;
        }
    }
    public static Pattern compile(string pattern) => new(pattern ?? throw new NullPointerException("Null regex"));
    public Matcher matcher(string input) => new(this, input ?? throw new NullPointerException("Script-thrown exception"));
    public static bool matches(string pattern, string input) => compile(pattern).matcher(input).matches();
    public string pattern() => source;
    public static string quote(string value) => OrgCCompat.Quote(value);

    public List<string> split(string input) => split(input, 0);

    public List<string> split(string input, int limit)
    {
        var text = input ?? string.Empty;
        var parts = new List<string>();
        var splitter = this.matcher(text);
        var start = 0;
        var applied = 0;
        var maxSplits = limit > 0 ? limit - 1 : int.MaxValue;
        while (applied < maxSplits && splitter.find())
        {
            var matchStart = splitter.start();
            var matchEnd = splitter.end();
            if (matchEnd == 0 && matchStart == 0)
            {
                continue;
            }

            parts.add(text.Substring(start, matchStart - start));
            start = matchEnd;
            applied++;
        }

        if (applied == 0)
        {
            parts.add(text);
            return parts;
        }

        parts.add(text.Substring(start));
        if (limit == 0)
        {
            while (parts.size() > 0 && parts.get(parts.size() - 1).Length == 0)
            {
                parts.remove(parts.size() - 1);
            }
        }

        return parts;
    }
}

public class Matcher
{
    private Pattern compiledPattern;
    private string input;
    private Match match;
    private bool matched;
    private int regionFrom;
    private int regionTo;
    private int nextSearch;
    private int offset;
    private string window;
    private bool anchoringBounds = true;
    private bool transparentBounds;

    public Matcher(Regex regex, string input) : this(Pattern.From(regex?.ToString()), input) { }

    public Matcher(Pattern pattern, string input)
    {
        compiledPattern = pattern;
        reset(input);
    }

    public Matcher reset()
    {
        matched = false;
        match = null;
        regionFrom = 0;
        regionTo = input?.Length ?? 0;
        nextSearch = regionFrom;
        offset = 0;
        window = null;
        return this;
    }

    public Matcher reset(string input)
    {
        this.input = input ?? string.Empty;
        return reset();
    }

    public bool matches()
    {
        var candidate = FindFrom(compiledPattern.Whole, regionFrom);
        var success = candidate.Success
            && candidate.Index + offset == regionFrom
            && candidate.Index + offset + candidate.Length == regionTo;
        Remember(candidate, success);
        wholeMatch = true;
        return success;
    }

    public bool lookingAt()
    {
        var candidate = FindFrom(compiledPattern.Prefix, regionFrom);
        var success = candidate.Success && candidate.Index + offset == regionFrom && candidate.Index + offset + candidate.Length <= regionTo;
        Remember(candidate, success);
        return success;
    }

    public bool find()
    {
        if (nextSearch > regionTo)
        {
            Remember(null, false);
            return false;
        }

        var candidate = FindFrom(compiledPattern.Regex, nextSearch);
        var success = candidate.Success && candidate.Index + offset + candidate.Length <= regionTo;
        if (!success)
        {
            Remember(candidate, false);
            nextSearch = regionTo + 1;
            return false;
        }

        Remember(candidate, true);
        return true;
    }

    public bool find(int start)
    {
        reset();
        if (start < 0 || start > input.Length)
        {
            throw new StringException("Starting index out of bounds (parameter 1): Illegal start index");
        }

        nextSearch = start;
        regionFrom = 0;
        regionTo = input.Length;
        return find();
    }

    public string group() => group(0);

    public string group(int index)
    {
        var captured = Captured(index);
        return captured.Success ? captured.Value : null;
    }

    private Group Captured(int index)
    {
        RequireMatch();
        if (index < 0 || index >= match.Groups.Count) throw new StringException("Group index out of bounds (parameter 1): No group " + index);
        return match.Groups[compiledPattern.Slot(index)];
    }

    public int groupCount() => compiledPattern.Regex.GetGroupNumbers().Length - 1;

    public int start() => start(0);

    public int start(int index)
    {
        var captured = Captured(index);
        return captured.Success ? captured.Index + offset : -1;
    }

    public int end() => end(0);

    public int end(int index)
    {
        var captured = Captured(index);
        return captured.Success ? captured.Index + offset + captured.Length : -1;
    }

    public string replaceAll(string replacement) => Replace(replacement, false);

    public string replaceFirst(string replacement) => Replace(replacement, true);

    public static string quoteReplacement(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return value;
        }

        return value.Replace("\\", "\\\\").Replace("$", "\\$");
    }

    public Matcher region(int start, int end)
    {
        if (start < 0 || start > input.Length) throw new StringException("Start/end index out of bounds: start");
        if (end < 0 || end > input.Length) throw new StringException("Start/end index out of bounds: end");
        if (start > end) throw new StringException("Start/end index out of bounds: start > end");

        reset();
        regionFrom = start;
        regionTo = end;
        nextSearch = start;
        return this;
    }

    private bool wholeMatch;
    private bool AtEnd => matched && match != null && match.Index + offset + match.Length == regionTo;
    public bool requireEnd() => AtEnd && OrgCCompat.EndsAnchored(compiledPattern.pattern());
    public bool hitEnd() => matched ? AtEnd && (wholeMatch || OrgCCompat.EndsAnchored(compiledPattern.pattern()) || OrgCCompat.CanExtend(compiledPattern.pattern())) : !wholeMatch;
    public int regionStart() => regionFrom;
    public int regionEnd() => regionTo;
    public Pattern pattern() => compiledPattern;
    public bool hasAnchoringBounds() => anchoringBounds;
    public bool hasTransparentBounds() => transparentBounds;

    public Matcher useAnchoringBounds(bool anchoring)
    {
        anchoringBounds = anchoring;
        return this;
    }

    public Matcher useTransparentBounds(bool transparent)
    {
        transparentBounds = transparent;
        return this;
    }

    public Matcher usePattern(Pattern next)
    {
        compiledPattern = next;
        matched = false;
        match = null;
        return this;
    }

    // Opaque bounds hide the text outside the region from the engine.
    private Match FindFrom(Regex regex, int start)
    {
        if (start < 0 || start > input.Length)
        {
            return Match.Empty;
        }

        if (transparentBounds || (regionFrom == 0 && regionTo == input.Length))
        {
            offset = 0;
            return regex.Match(input, start);
        }

        window ??= input.Substring(regionFrom, regionTo - regionFrom);
        offset = regionFrom;
        return regex.Match(window, start - regionFrom);
    }

    private void Remember(Match candidate, bool success)
    {
        match = candidate;
        matched = success;
        wholeMatch = false;
        if (success)
        {
            nextSearch = candidate.Index + offset + (candidate.Length == 0 ? 1 : candidate.Length);
        }
    }

    private void RequireMatch()
    {
        if (!matched || match == null)
        {
            throw new StringException("No match found");
        }
    }

    private string Replace(string replacement, bool firstOnly)
    {
        reset();
        var text = replacement ?? string.Empty;
        if (text.IndexOfAny(new[] { '\\', '$' }) >= 0 && compiledPattern.Regex.IsMatch(input)) Wide13AText.CheckReplacement(compiledPattern.Regex, text);
        var builder = new global::System.Text.StringBuilder();
        var cursor = 0;
        while (find())
        {
            builder.Append(input, cursor, start() - cursor);
            builder.Append(ExpandReplacement(text));
            cursor = end();
            if (firstOnly)
            {
                break;
            }
        }

        builder.Append(input, cursor, input.Length - cursor);
        reset();
        return builder.ToString();
    }

    private string ExpandReplacement(string replacement)
    {
        var builder = new global::System.Text.StringBuilder();
        for (var i = 0; i < replacement.Length; i++)
        {
            var ch = replacement[i];
            if (ch == '\\' && i + 1 < replacement.Length)
            {
                builder.Append(replacement[++i]);
                continue;
            }

            if (ch == '$' && i + 1 < replacement.Length && replacement[i + 1] == '{' && replacement.IndexOf('}', i) is > 0 and var close)
            {
                builder.Append(match.Groups[replacement.Substring(i + 2, close - i - 2)].Value);
                i = close;
                continue;
            }

            if (ch == '$' && i + 1 < replacement.Length && char.IsDigit(replacement[i + 1]))
            {
                var index = 0;
                var digits = i + 1;
                while (digits < replacement.Length && char.IsDigit(replacement[digits]))
                {
                    var next = index * 10 + (replacement[digits] - '0');
                    if (next > groupCount())
                    {
                        break;
                    }

                    index = next;
                    digits++;
                }

                if (digits > i + 1)
                {
                    builder.Append(group(index) ?? string.Empty);
                    i = digits - 1;
                    continue;
                }
            }

            builder.Append(ch);
        }

        return builder.ToString();
    }
}

public enum JSONToken
{
    NOT_AVAILABLE, START_OBJECT, END_OBJECT, START_ARRAY, END_ARRAY, FIELD_NAME,
    VALUE_STRING, VALUE_NUMBER_INT, VALUE_NUMBER_FLOAT, VALUE_TRUE, VALUE_FALSE, VALUE_NULL,
    VALUE_EMBEDDED_OBJECT
}

public partial class JSONParser
{
    private readonly byte[] utf8;
    private readonly List<(JSONToken Token, string Text, string Name, int Start, int End)> tokens = new();
    private int index = -1;
    private bool currentCleared;
    private bool tokensReady;
    private JSONToken? lastClearedToken;

    public JSONParser(string json)
    {
        utf8 = global::System.Text.Encoding.UTF8.GetBytes(json ?? "null");
    }

    private void EnsureTokens()
    {
        if (tokensReady)
        {
            return;
        }

        try
        {
            ReadTokens();
            tokensReady = true;
        }
        catch (JSONException)
        {
            tokens.Clear();
            throw;
        }
        catch (global::System.Exception ex)
        {
            tokens.Clear();
            throw new JSONException(ex.Message, ex);
        }
    }

    private void ReadTokens()
    {
        if (utf8.All(b => b is (byte)' ' or (byte)'\t' or (byte)'\r' or (byte)'\n')) return;
        var reader = new Utf8JsonReader(utf8, new JsonReaderOptions { MaxDepth = Wide6ECompat.JsonDepth + 1 });
        var contexts = new List<string> { null };
        while (reader.Read())
        {
            if (PastLimit(ref reader)) return;
            var start = (int)reader.TokenStartIndex;
            var end = (int)reader.BytesConsumed;
            switch (reader.TokenType)
            {
                case JsonTokenType.StartObject:
                    tokens.Add((JSONToken.START_OBJECT, "{", contexts[^1], start, end));
                    contexts.Add(null);
                    break;
                case JsonTokenType.EndObject:
                    if (contexts.Count > 1)
                    {
                        contexts.RemoveAt(contexts.Count - 1);
                    }

                    tokens.Add((JSONToken.END_OBJECT, "}", contexts[^1], start, end));
                    break;
                case JsonTokenType.StartArray:
                    tokens.Add((JSONToken.START_ARRAY, "[", contexts[^1], start, end));
                    contexts.Add(null);
                    break;
                case JsonTokenType.EndArray:
                    if (contexts.Count > 1)
                    {
                        contexts.RemoveAt(contexts.Count - 1);
                    }

                    tokens.Add((JSONToken.END_ARRAY, "]", contexts[^1], start, end));
                    break;
                case JsonTokenType.PropertyName:
                    var pendingName = Wide6ECompat.JsonText(ref reader);
                    contexts[^1] = pendingName;
                    tokens.Add((JSONToken.FIELD_NAME, pendingName, pendingName, start, end));
                    break;
                case JsonTokenType.String:
                    tokens.Add((JSONToken.VALUE_STRING, Wide6ECompat.JsonText(ref reader), contexts[^1], start, end));
                    break;
                case JsonTokenType.Number:
                    var raw = global::System.Text.Encoding.UTF8.GetString(reader.ValueSpan);
                    var numberToken = raw.IndexOfAny(new[] { '.', 'e', 'E' }) >= 0
                        ? JSONToken.VALUE_NUMBER_FLOAT
                        : JSONToken.VALUE_NUMBER_INT;
                    tokens.Add((numberToken, raw, contexts[^1], start, end));
                    break;
                case JsonTokenType.True:
                    tokens.Add((JSONToken.VALUE_TRUE, "true", contexts[^1], start, end));
                    break;
                case JsonTokenType.False:
                    tokens.Add((JSONToken.VALUE_FALSE, "false", contexts[^1], start, end));
                    break;
                case JsonTokenType.Null:
                    tokens.Add((JSONToken.VALUE_NULL, "null", contexts[^1], start, end));
                    break;
            }
        }
    }

    public JSONToken? nextToken()
    {
        EnsureTokens();
        if (index + 1 >= tokens.Count) CheckDepth();
        index++;
        currentCleared = false;
        return index < tokens.Count ? tokens[index].Token : null;
    }

    public JSONToken? nextValue()
    {
        var token = nextToken();
        if (token == JSONToken.FIELD_NAME)
        {
            token = nextToken();
        }

        return token;
    }

    public void skipChildren()
    {
        if (!hasCurrentToken())
        {
            return;
        }

        var token = tokens[index].Token;
        if (token is not (JSONToken.START_OBJECT or JSONToken.START_ARRAY))
        {
            return;
        }

        index = FindValueEnd(index);
    }

    public JSONToken? getCurrentToken() =>
        hasCurrentToken() ? tokens[index].Token : null;
    public string getText() => hasCurrentToken() ? tokens[index].Text : null;
    public string getCurrentName() => hasCurrentToken() ? tokens[index].Name : null;

    public int getIntegerValue()
    {
        RequireToken("Integer", JSONToken.VALUE_NUMBER_INT);
        try
        {
            return int.Parse(getText(), NumberStyles.Integer, CultureInfo.InvariantCulture);
        }
        catch (Exception ex)
        {
            throw new JSONException("Current JSON token is not an Integer", ex);
        }
    }

    public decimal getDecimalValue()
    {
        RequireNumericToken("Decimal", JSONToken.VALUE_NUMBER_INT, JSONToken.VALUE_NUMBER_FLOAT);
        try
        {
            return decimal.Parse(getText(), NumberStyles.Float, CultureInfo.InvariantCulture);
        }
        catch (Exception ex)
        {
            throw new JSONException("Current JSON token is not a Decimal", ex);
        }
    }

    public bool getBooleanValue()
    {
        var token = RequireCurrentToken("Boolean");
        if (token == JSONToken.VALUE_TRUE)
        {
            return true;
        }

        if (token == JSONToken.VALUE_FALSE)
        {
            return false;
        }

        throw new JSONException("Current token (" + token + ") not of boolean type");
    }

    public double getDoubleValue()
    {
        RequireToken("Double", JSONToken.VALUE_NUMBER_FLOAT);
        try
        {
            return double.Parse(getText(), CultureInfo.InvariantCulture);
        }
        catch (Exception ex)
        {
            throw new JSONException("Current JSON token is not a Double", ex);
        }
    }

    public long getLongValue()
    {
        RequireToken("Long", JSONToken.VALUE_NUMBER_INT);
        try
        {
            return long.Parse(getText(), NumberStyles.Integer, CultureInfo.InvariantCulture);
        }
        catch (Exception ex)
        {
            throw new JSONException("Current JSON token is not a Long", ex);
        }
    }

    public Blob getBlobValue()
    {
        var text = RequireStringText("Blob");
        try
        {
            return new Blob(Convert.FromBase64String(text));
        }
        catch (FormatException ex)
        {
            throw new JSONException("Current JSON token is not a Base64 Blob", ex);
        }
    }

    public Date getDateValue()
    {
        var text = RequireStringText("Date");
        try
        {
            return Date.valueOf(text);
        }
        catch (Exception ex)
        {
            throw new JSONException("Current JSON token is not an ISO-8601 Date", ex);
        }
    }

    public Datetime getDatetimeValue()
    {
        var text = RequireStringText("Datetime");
        try
        {
            return Datetime.valueOfGmt(text);
        }
        catch (Exception ex)
        {
            throw new JSONException("Current JSON token is not an ISO-8601 Datetime", ex);
        }
    }

    public Time getTimeValue()
    {
        var text = RequireStringText("Time");
        try
        {
            return ParseJsonTime(text);
        }
        catch (Exception ex)
        {
            throw new JSONException("Current JSON token is not an ISO-8601 Time", ex);
        }
    }

    public ID getIdValue()
    {
        var text = RequireStringText("ID");
        try
        {
            return ID.valueOf(text);
        }
        catch (Exception ex)
        {
            throw new JSONException("Current JSON token is not a valid ID", ex);
        }
    }

    public void clearCurrentToken()
    {
        if (!hasCurrentToken())
        {
            return;
        }

        lastClearedToken = tokens[index].Token;
        currentCleared = true;
    }

    public JSONToken? getLastClearedToken() => lastClearedToken;

    public bool hasCurrentToken() => !currentCleared && index >= 0 && index < tokens.Count;

    private JSONToken RequireCurrentToken(string typeName)
    {
        if (!hasCurrentToken())
        {
            throw new JSONException("No current JSON token to read as " + typeName);
        }

        return tokens[index].Token;
    }

    private void RequireToken(string typeName, JSONToken expected)
    {
        var token = RequireCurrentToken(typeName);
        if (token != expected)
        {
            throw new JSONException("Current token (" + token + ") is not " + expected);
        }
    }

    private void RequireNumericToken(string typeName, params JSONToken[] expected)
    {
        var token = RequireCurrentToken(typeName);
        foreach (var candidate in expected)
        {
            if (token == candidate)
            {
                return;
            }
        }

        throw new JSONException("Current token (" + token + ") not numeric, can not use numeric value accessors");
    }

    private string RequireStringText(string typeName)
    {
        RequireToken(typeName, JSONToken.VALUE_STRING);
        return getText() ?? string.Empty;
    }

    private static Time ParseJsonTime(string value)
    {
        var text = (value ?? string.Empty).Trim().TrimEnd('Z');
        var parts = text.Split(':');
        var hour = parts.Length > 0 ? int.Parse(parts[0], CultureInfo.InvariantCulture) : 0;
        var minute = parts.Length > 1 ? int.Parse(parts[1], CultureInfo.InvariantCulture) : 0;
        var secondParts = (parts.Length > 2 ? parts[2] : "0").Split('.');
        var second = int.Parse(secondParts[0], CultureInfo.InvariantCulture);
        var millisecond = secondParts.Length > 1
            ? int.Parse(secondParts[1].PadRight(3, '0')[..3], CultureInfo.InvariantCulture)
            : 0;
        return Time.newInstance(hour, minute, second, millisecond);
    }

    public object readValueAs(Type apexType) => ReadCurrentValue(apexType, false);

    public object readValueAsStrict(Type apexType) => ReadCurrentValue(apexType, true);

    private object ReadCurrentValue(Type apexType, bool strict)
    {
        var endIndex = PrepareCurrentValue();
        var json = CurrentValueJson(index, endIndex);
        var result = strict ? JSON.deserializeStrict(json, apexType) : JSON.deserialize(json, apexType);
        index = endIndex;
        currentCleared = false;
        return result;
    }

    private int PrepareCurrentValue()
    {
        if (index < 0 || index >= tokens.Count)
        {
            if (nextToken() == null)
            {
                throw new JSONException("No JSON value available to read");
            }
        }

        if (tokens[index].Token == JSONToken.FIELD_NAME)
        {
            if (nextToken() == null)
            {
                throw new JSONException("No JSON value available to read");
            }
        }

        var token = tokens[index].Token;
        if (token is JSONToken.END_OBJECT or JSONToken.END_ARRAY)
        {
            throw new JSONException("Current JSON token is not a value");
        }

        return FindValueEnd(index);
    }

    private int FindValueEnd(int start)
    {
        var token = tokens[start].Token;
        if (token is not (JSONToken.START_OBJECT or JSONToken.START_ARRAY))
        {
            return start;
        }

        var depth = 0;
        for (var i = start; i < tokens.Count; i++)
        {
            var current = tokens[i].Token;
            if (current is JSONToken.START_OBJECT or JSONToken.START_ARRAY)
            {
                depth++;
            }
            else if (current is JSONToken.END_OBJECT or JSONToken.END_ARRAY)
            {
                depth--;
                if (depth == 0)
                {
                    return i;
                }
            }
        }

        CheckDepth();
        throw new JSONException("Unterminated JSON value");
    }

    private string CurrentValueJson(int start, int end)
    {
        var startByte = tokens[start].Start;
        var endByte = tokens[end].End;
        return global::System.Text.Encoding.UTF8.GetString(utf8, startByte, endByte - startByte);
    }
}

public static partial class JSON
{
    public static JSONGenerator createGenerator(bool pretty) => new(pretty);
    public static JSONParser createParser(string json) => new(json);
    [ThreadStatic] private static bool apexOrder;

    // User code sees the org's key order: attributes first, maps reversed, Apex class fields sorted descending.
    public static string UserSerialize(object value) => UserSerialize(value, false);
    public static string UserSerialize(object value, bool suppressApexObjectNulls)
    {
        apexOrder = true;
        try { return WriteUser(value, suppressApexObjectNulls); }
        finally { apexOrder = false; }
    }
    public static string UserSerializePretty(object value) => UserSerializePretty(value, false);
    public static string UserSerializePretty(object value, bool suppressApexObjectNulls)
    {
        apexOrder = true;
        try { return serializePretty(value, suppressApexObjectNulls); }
        finally { apexOrder = false; }
    }

    private static JSONException NotAList(object value, global::System.Type target) => value is string text
        ? new JSONException("Expected " + ApexCovariance.Name(target) + " but found \"" + text + "\" at [line:1, column:2]")
        : new JSONException("Malformed JSON: Expected '[' at the beginning of List/Set");

    public static string serialize(object value) => serialize(value, false);
    public static string serialize(object value, bool suppressApexObjectNulls) =>
        JsonSerializer.Serialize(ToPlain(value, suppressApexObjectNulls), DoubleFormat.Options);
    public static string serializePretty(object value) => serializePretty(value, false);
    public static string serializePretty(object value, bool suppressApexObjectNulls)
    {
        var generator = createGenerator(true);
        generator.writeObject(ToPlain(value, suppressApexObjectNulls));
        return generator.getAsString();
    }
    public static object deserializeUntyped(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json, Wide6ECompat.JsonOptions);
            return FromElement(document.RootElement);
        }
        catch (JSONException)
        {
            throw;
        }
        catch (global::System.Exception ex)
        {
            if (ex is JsonException && Wide15AJsonEnd.Scan(json) is { CutNumber: true } cutNumber) throw new JSONException(cutNumber.Message, ex);
            if (ex is JsonException && JsonLeadingValue.TryRead(json, out var leading))
            {
                using var first = JsonDocument.Parse(leading);
                return FromElement(first.RootElement);
            }
            if (ex is JsonException && json != null && string.IsNullOrWhiteSpace(json)) throw new JSONException("no content to map to Object due to end of input", ex);
            if (ex is JsonException && Wide15AJsonEnd.Scan(json) is { } cut) throw new JSONException(cut.Message, ex);
            if (ex is JsonException && Wide10MCompat.JsonError(json) is { } malformed) throw new JSONException(malformed, ex);
            if (ex is JsonException && JsonEndOfInput.Describe(json) is { } truncated) throw new JSONException(truncated, ex);
            throw new JSONException(ex.Message, ex);
        }
    }

    public static object deserialize(string json, Type apexType) => Deserialize(json, apexType, false);

    public static object deserializeStrict(string json, Type apexType) => Deserialize(json, apexType, true);

    private static object Deserialize(string json, Type apexType, bool strict)
    {
        try { return DeserializeCore(json, apexType, strict); }
        catch (StringException e) when (!e.Data.Contains("w22c")) { throw new JSONException(e.Message, e); }
        catch (FormatException e) { throw new JSONException(e.Message, e); }
    }

    private static object DeserializeCore(string json, Type apexType, bool strict)
    {
        if (json == null) throw new NullPointerException("Argument cannot be null.");
        object untyped;
        try { untyped = deserializeUntyped(json); }
        catch (JSONException e) when (string.IsNullOrWhiteSpace(json)) { throw new JSONException("No content to map to Object due to end of input", e.InnerException ?? e); }
        catch (JSONException e) when (e.InnerException is JsonException && apexType?.clr() is { IsGenericType: true } t &&
            (t.GetGenericTypeDefinition() == typeof(List<>) || t.GetGenericTypeDefinition() == typeof(Set<>)) &&
            !string.IsNullOrWhiteSpace(json) && json.TrimStart()[0] != '[')
        {
            throw new JSONException("Malformed JSON: Expected '[' at the beginning of List/Set", e);
        }
        if (apexType == null) return untyped;
        var target = apexType.clr();
        if (TopLevel(untyped, apexType, target)) return null;
        BeginRead(untyped, target);
        if (ReadRoot(untyped, target, strict, out var root)) return root;
        if (target != null && target.IsGenericType && untyped != null)
        {
            var generic = target.GetGenericTypeDefinition();
            if (generic == typeof(List<>) || generic == typeof(Set<>) || generic == typeof(Map<,>)) return ConvertValue(untyped, target, strict);
        }

        if (target == typeof(SObject) && untyped is Map<string, object> record && string.Equals(apexType.getName(), "SObject", StringComparison.OrdinalIgnoreCase))
        {
            return ConvertValue(record, target, strict);
        }

        if (untyped is decimal fraction && (ApexBoxing.Underlying(target) ?? Nullable.GetUnderlyingType(target) ?? target) is var whole && (whole == typeof(int) || whole == typeof(long)))
            untyped = decimal.Truncate(fraction);
        if (target != null && target != typeof(object) && (untyped is not Map<string, object> || (target.IsGenericType && target.GetGenericTypeDefinition() == typeof(Map<,>))))
        {
            return ConvertValue(untyped, target, strict);
        }

        if (untyped is Map<string, object> place && typeof(Location).IsAssignableFrom(target)) return ConvertValue(place, target, strict);
        var instance = CreateDeserializeInstance(apexType);
        if (instance is SObject sobj && untyped is Map<string, object> map)
        {
            PopulateSObject(sobj, map, strict); sobj.FromJson = true;
            return sobj;
        }

        if (untyped is Map<string, object> fields)
        {
            Populate(instance, fields, strict);
        }

        return instance;
    }

    private static object CreateDeserializeInstance(Type apexType)
    {
        var clr = apexType.clr();
        Wide6BCompat.CheckConcrete(clr);
        if (clr != null && typeof(SObject).IsAssignableFrom(clr))
        {
            return apexType.newInstance();
        }

        if (clr != null && clr.GetConstructor(global::System.Type.EmptyTypes) != null)
        {
            return Activator.CreateInstance(clr);
        }

        return CreateInstance(clr ?? typeof(object));
    }

    private static void Populate(object instance, Map<string, object> fields, bool strict)
    {
        JsonAccessRules.CheckDeserialize(instance?.GetType());
        Wide6DCompat.ClearDefaults(instance);
        const BindingFlags flags =
            BindingFlags.Instance |
            BindingFlags.Public |
            BindingFlags.NonPublic |
            BindingFlags.DeclaredOnly;
        CheckRepeatedKeys(instance?.GetType(), fields, flags);
        foreach (var jsonKey in fields.keySet())
        {
            if (jsonKey != null && SkipMember(instance, jsonKey, strict, flags)) continue;
            if (string.IsNullOrEmpty(jsonKey)) continue;
            var known = false;
            var member = MemberName(instance.GetType(), jsonKey, flags);
            for (var type = instance.GetType(); type != null && type != typeof(object); type = type.BaseType)
            {
                var key = member;
                var prop = type.GetProperty(key, flags)
                    ?? type.GetProperty(char.ToUpperInvariant(key[0]) + key.Substring(1), flags)
                    ?? type.GetProperty(key + "_kw", flags)
                    ?? type.GetProperties(flags).FirstOrDefault(p => string.Equals(JsonName(p.Name), key, StringComparison.OrdinalIgnoreCase));
                if (prop != null)
                {
                    known = true;
                    if (prop.CanWrite)
                    {
                        prop.SetValue(instance, Field(fields, jsonKey, prop.PropertyType, instance, strict));
                    }
                }

                var field = type.GetField(key, flags) ?? type.GetField(key + "_kw", flags)
                    ?? type.GetFields(flags).FirstOrDefault(f => string.Equals(JsonName(f.Name), key, StringComparison.OrdinalIgnoreCase));
                if (field != null)
                {
                    known = true;
                    field.SetValue(instance, Field(fields, jsonKey, field.FieldType, instance, strict));
                }
            }

            if (strict && !known)
            {
                throw new JSONException("Unknown field: " + ApexTypeName(instance.GetType()) + "." + jsonKey);
            }
        }
    }

    // Apex matches JSON keys to class members regardless of case.
    private static string MemberName(global::System.Type type, string key, BindingFlags flags)
    {
        string loose = null;
        for (; type != null && type != typeof(object); type = type.BaseType)
            foreach (var m in type.GetMembers(flags))
            {
                if (m is not (FieldInfo or PropertyInfo)) continue;
                if (m.Name == key || m.Name == key + "_kw") return key;
                if (loose == null && string.Equals(JsonName(m.Name), key, StringComparison.OrdinalIgnoreCase)) loose = JsonName(m.Name);
            }
        return loose ?? key;
    }

    private static string ApexTypeName(global::System.Type type)
    {
        if (type == null) return "Object";
        if (type.DeclaringType == null) return type.Name;
        return ApexTypeName(type.DeclaringType) + "." + type.Name;
    }

    private static object ConvertValue(object value, global::System.Type target, bool strict = false)
    {
        if (value == null) return null;
        if (target == null || target == typeof(object)) return value;
        var wrapped = ApexBoxing.Underlying(target);
        if (wrapped != null) return ApexBoxing.Wrap(ConvertValue(value, wrapped, strict), target);
        var underlying = Nullable.GetUnderlyingType(target) ?? target;
        if (underlying.IsInstanceOfType(value) && underlying != typeof(string)) return value;
        if (underlying == typeof(bool)) return Wide10CCompat.JsonScalar(value, underlying);
        if (underlying == typeof(string)) return Convert.ToString(value, CultureInfo.InvariantCulture);
        if (underlying == typeof(int)) return Wide10CCompat.JsonScalar(value, underlying);
        if (underlying == typeof(long)) return Wide10CCompat.JsonScalar(value, underlying);
        if (underlying == typeof(short)) return Wide10CCompat.JsonScalar(value, underlying);
        if (underlying == typeof(byte)) return Wide10CCompat.JsonScalar(value, underlying);
        if (underlying == typeof(decimal)) return Wide10CCompat.JsonScalar(value, underlying);
        if (underlying == typeof(double)) return Wide10CCompat.JsonScalar(value, underlying);
        if (underlying == typeof(float)) return Wide10CCompat.JsonScalar(value, underlying);
        if (underlying == typeof(ID)) return value is ID id ? id : ID.valueOf(Convert.ToString(value, CultureInfo.InvariantCulture));
        if (value is int year && year is > 0 and < 10000 && (underlying == typeof(Datetime) || underlying == typeof(Date)))
        {
            // A bare number is read as a year.
            var moment = Datetime.newInstanceGmt(year, 1, 1, 0, 0, 0);
            return underlying == typeof(Date) ? moment.dateGmt() : moment;
        }
        if (underlying == typeof(Date)) return value is Date date ? date : Wide6CCompat.JsonDate(Convert.ToString(value, CultureInfo.InvariantCulture));
        if (underlying == typeof(Datetime)) return value is Datetime datetime ? datetime : Wide6CCompat.JsonDatetime(Convert.ToString(value, CultureInfo.InvariantCulture));
        if (underlying == typeof(Time)) return value is Time time ? time : ParseTime(Convert.ToString(value, CultureInfo.InvariantCulture));
        if (underlying == typeof(Blob))
        {
            if (value is Blob blob) return blob;
            var text = Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
            try
            {
                return new Blob(Convert.FromBase64String(text));
            }
            catch (FormatException)
            {
                return Blob.valueOf(text);
            }
        }

        if (underlying.IsGenericType && underlying.GetGenericTypeDefinition() == typeof(List<>))
        {
            var itemType = underlying.GetGenericArguments()[0];
            if (value is not global::System.Collections.IList) throw NotAList(value, underlying);
            var list = (global::System.Collections.IList)Activator.CreateInstance(underlying);
            if (value is IEnumerable enumerable and not string)
            {
                foreach (var item in enumerable)
                {
                    list.Add(Item(value, list.Count, item, itemType, strict));
                }
            }

            return list;
        }

        if (underlying.IsEnum)
        {
            if (value is string bad && !Enum.TryParse(underlying, bad, true, out _)) throw new JSONException("The type " + ApexExceptions.TypeName(underlying) + " does not have an enum value " + bad);
            return value is string enumName ? Enum.Parse(underlying, enumName, true) : Enum.ToObject(underlying, value);
        }

        if (underlying.IsGenericType && underlying.GetGenericTypeDefinition() == typeof(Set<>))
        {
            var itemType = underlying.GetGenericArguments()[0];
            if (value is not global::System.Collections.IList) throw NotAList(value, underlying);
            var set = Activator.CreateInstance(underlying);
            var add = underlying.GetMethod("add");
            if (value is IEnumerable enumerable and not string)
            {
                { var at = 0; foreach (var item in enumerable) add.Invoke(set, new[] { Item(value, at++, item, itemType, strict) }); }
            }

            return set;
        }

        if (underlying.IsGenericType && underlying.GetGenericTypeDefinition() == typeof(Map<,>))
        {
            var keyType = underlying.GetGenericArguments()[0];
            var valueType = underlying.GetGenericArguments()[1];
            if (value is not Map<string, object>) throw new JSONException("Malformed JSON: Expected '{' at the beginning of Map");
            var map = Activator.CreateInstance(underlying);
            var put = underlying.GetMethod("put");
            if (value is Map<string, object> source && put != null)
            {
                foreach (var key in source.keySet())
                {
                    put.Invoke(map, new[] { EntryKey(source, key, keyType, strict), Entry(source, key, source.get(key), valueType, strict) });
                }
            }

            return map;
        }

        if (value is Map<string, object> place && underlying == typeof(Address)) return Address.FromJson(place);
        if (value is string uid && underlying == typeof(UUID)) return UUID.fromString(uid);
        if (value is Map<string, object> spot && underlying == typeof(Location)) return Location.FromJson(spot);
        if (value is Map<string, object> && (underlying.IsInterface && underlying.Namespace == "Apex.System" && !underlying.IsGenericType || underlying.Assembly != typeof(JSON).Assembly)) Wide6BCompat.CheckConcrete(underlying);
        if (value is Map<string, object> nested && underlying.IsClass && underlying != typeof(string))
        {
            var sobjectName = underlying.Name;
            if (underlying == typeof(SObject))
            {
                sobjectName = nested.get("attributes") is Map<string, object> attributes ? attributes.get("type") as string : null;
                if (string.IsNullOrEmpty(sobjectName)) throw new JSONException("Nested object for polymorphic foreign key must have an attributes field before any other fields.");
            }

            var child = typeof(SObject).IsAssignableFrom(underlying)
                ? SchemaCatalog.NewSObject(sobjectName)
                : CreateInstance(underlying);
            if (child is SObject sobj)
            {
                PopulateTop(sobj, nested, strict, underlying); sobj.FromJson = true;
                return sobj;
            }

            Populate(child, nested, strict);
            return child;
        }

        return value;
    }

    private static Time ParseTime(string value)
    {
        var text = (value ?? string.Empty).Trim().TrimEnd('Z');
        var parts = text.Split(':');
        var hour = parts.Length > 0 ? int.Parse(parts[0], CultureInfo.InvariantCulture) : 0;
        var minute = parts.Length > 1 ? int.Parse(parts[1], CultureInfo.InvariantCulture) : 0;
        var secondParts = (parts.Length > 2 ? parts[2] : "0").Split('.');
        var second = int.Parse(secondParts[0], CultureInfo.InvariantCulture);
        var millisecond = secondParts.Length > 1 ? int.Parse(secondParts[1].PadRight(3, '0')[..3], CultureInfo.InvariantCulture) : 0;
        return Time.newInstance(hour, minute, second, millisecond);
    }

    private static void PopulateSObject(SObject sobj, Map<string, object> map, bool strict = false)
    {
        sobj.FlatFields.EnsureCapacity(map.Count);
        foreach (var given in map.keySet())
        {
            var key = ProjectNamespace.Local(given);
            if (string.Equals(key, "attributes", StringComparison.OrdinalIgnoreCase))
            {
                CheckAttributes(map, given);
                continue;
            }

            if (userRead && ReadMember(sobj, map, given, key, strict)) continue;
            if (strict && !IsKnownSObjectJsonName(sobj, key))
            {
                throw new JSONException("No such column '" + key + "' on sobject of type " + sobj.ApiName);
            }

            var value = map.get(given);
            if (value is Map<string, object> relation && relation.containsKey("records"))
            {
                var children = new List<SObject>();
                if (relation.get("records") is global::System.Collections.IEnumerable rows)
                {
                    foreach (var row in rows)
                    {
                        if (row is SObject child)
                        {
                            children.add(child);
                        }
                        else if (row is Map<string, object> childMap)
                        {
                            var typeName = userRead ? SoqlCompat.Child(sobj.ApiName, key)?.getChildSObject().ToString() ?? "SObject" : "SObject";
                            if (childMap.get("attributes") is Map<string, object> attributes && attributes.get("type") is string named)
                            {
                                typeName = named;
                            }

                            var created = SchemaCatalog.NewSObject(typeName);
                            PopulateSObject(created, childMap, strict);
                            children.add(created);
                        }
                    }
                }

                sobj.putSObjects(key, children);
                continue;
            }

            if (value is Map<string, object> parentMap && parentMap.get("attributes") is Map<string, object>)
            {
                var parentType = "SObject";
                if (parentMap.get("attributes") is Map<string, object> parentAttributes && parentAttributes.get("type") is string parentNamed)
                {
                    parentType = parentNamed;
                }

                var parent = SchemaCatalog.NewSObject(parentType);
                PopulateSObject(parent, parentMap, strict);
                sobj.putSObject(key, parent);
                continue;
            }

            if (value is Map<string, object> bare && Wide6ACompat.ParentType(sobj, key) is { } bareType)
            {
                var parent = SchemaCatalog.NewSObject(bareType);
                PopulateBare(parent, bare, strict);
                sobj.putSObject(key, parent);
                continue;
            }

            if (Wide15ADecimal.ShiftOf(value) > 0) value = (decimal)value;
            var read = RecordField(sobj, map, given, key, value);
            sobj.put(key, read);
            if (userRead && read is decimal && value is not null && RecordKind(sobj, key, out _) is "double" or "currency" or "percent") NoteReal(sobj, key, read);
        }
        if (userRead) sobj.NoteJsonOrder(map.keySet().Any(k => string.Equals(k, "attributes", StringComparison.OrdinalIgnoreCase)));
    }

    // Numeric fields accept their value as a JSON string.
    private static object QuotedNumber(SObject sobj, string key, string text)
    {
        if (text.Length == 0 || !(char.IsDigit(text[0]) || text[0] == '-')) return text;
        switch (SoqlCompat.Field(sobj.ApiName, key)?.getType())
        {
            case DisplayType.INTEGER when int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var i): return i;
            case DisplayType.LONG when long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var l): return l;
            case DisplayType.DOUBLE or DisplayType.CURRENCY or DisplayType.PERCENT
                when decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var d): return d;
        }
        return text;
    }

    private static bool IsKnownSObjectJsonName(SObject sobj, string key)
    {
        if (string.IsNullOrEmpty(key) || sobj == null) return false;
        var describe = SchemaCatalog.GetType(sobj.ApiName)?.getDescribe();
        if (describe == null) return false;
        if (describe.fields.getMap().containsKey(key)) return true;

        foreach (var child in describe.getChildRelationships())
        {
            if (string.Equals(child.getRelationshipName(), key, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        foreach (var field in describe.fields.getMap().values())
        {
            if (string.Equals(field.getDescribe().getRelationshipName(), key, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static object CreateInstance(global::System.Type target)
    {
        if (target.GetConstructor(global::System.Type.EmptyTypes) != null)
        {
            return Activator.CreateInstance(target);
        }

        return global::System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(target);
    }

    private static object ToPlain(object value, bool suppressApexObjectNulls) =>
        ToPlain(value, new HashSet<object>(ReferenceEqualityComparer.Instance), suppressApexObjectNulls);

    private static object ToPlain(object value, HashSet<object> visiting, bool suppressApexObjectNulls)
    {
        switch (value)
        {
            case null: return null;
            case ApexDecimal or decimal when apexOrder: return Wide15ANumber.Of(value);
            case ApexDouble or double when apexOrder && ApexBoxing.Unbox(value) is double nf && !double.IsFinite(nf): return Wide15ANumber.Raw(DoubleFormat.Text(nf));
            case ApexValue wrapped: return wrapped.Raw;
            case SObject sobj:
                var dict = new Dictionary<string, object>(sobj.FlatFields.Count + 1);
                var attributes = new Dictionary<string, object> { ["type"] = sobj.ApiName };
                if ((apexOrder ? sobj.JsonUrlId() : sobj.Id?.ToString()) is { } urlId) attributes["url"] = "/services/data/v68.0/sobjects/" + (sobj.NamedType ?? sobj.ApiName) + "/" + urlId;
                if (apexOrder) dict["attributes"] = attributes;
                foreach (var pair in sobj.JsonFields())
                {
                    dict[pair.Key] = ShownOut(sobj, pair.Key, pair.Value, visiting, suppressApexObjectNulls);
                }
                foreach (var parent in sobj.GetParents())
                {
                    if (apexOrder && sobj.OmitsInJson(parent.Key, parent.Value)) continue;
                    dict[parent.Key] = ToPlain(parent.Value, visiting, suppressApexObjectNulls);
                }

                foreach (var child in sobj.GetChildren())
                {
                    if (apexOrder && sobj.OmitsInJson(child.Key, child.Value)) continue;
                    dict[child.Key] = apexOrder ? new Dictionary<string, object>
                    {
                        ["totalSize"] = PageSize(child.Value),
                        ["done"] = PageDone(child.Value),
                        ["records"] = ToPlain(child.Value, visiting, suppressApexObjectNulls)
                    } : new Dictionary<string, object>
                    {
                        ["records"] = ToPlain(child.Value, visiting, suppressApexObjectNulls),
                        ["totalSize"] = child.Value?.size() ?? 0,
                        ["done"] = true
                    };
                }

                dict["attributes"] = attributes;
                return apexOrder ? sobj.JsonListed(dict) : dict;
            case System.AccessLevel when apexOrder:
                throw new JSONException("Type unsupported in JSON: common.apex.methods.AccessLevelEnum");
            case Type or Pattern or Matcher or Exception when apexOrder:
                CheckWritable(value);
                return ToPlainApexObject(value, visiting, suppressApexObjectNulls);
            case TimeZone or Compression.ZipEntry or Compression.ZipReader or Compression.ZipWriter when apexOrder:
                throw UnsupportedWide18C(value);
            case JSONParser when apexOrder:
                throw new JSONException("Type unsupported in JSON: common.apex.json.ApexJsonParser");
            case SObjectField or SObjectType:
                throw new JSONException("Apex Type unsupported in JSON: Schema." + value.GetType().Name);
            case DescribeSObjectResult described:
                return new Dictionary<string, object> { ["name"] = described.getName(), ["label"] = described.getLabel(), ["keyPrefix"] = described.getKeyPrefix(), ["custom"] = described.isCustom() };
            case DescribeFieldResult describedField:
                return new Dictionary<string, object> { ["name"] = describedField.getName(), ["label"] = describedField.getLabel(), ["type"] = describedField.getType().ToString().ToLowerInvariant() };
            case Blob blob: return Convert.ToBase64String(blob.bytes());
            case ID id: return id.ToString();
            case AggregateResult aggregate: return ToPlain((SObject)aggregate, visiting, suppressApexObjectNulls);
            case Location place: return place.ToJson();
            case RecordTypeInfo typeInfo when apexOrder: return typeInfo.Json();
            case Schema.PicklistEntry entry when apexOrder: return entry.Json();
            case ChildRelationship link when apexOrder: return link.Json();
            case Database.Error or Database.SaveResult or Database.MergeResult or Database.DMLOptions or Database.EmailHeader or Database.DuplicateRuleHeader or Database.AssignmentRuleHeader when apexOrder && Wide22BDml.Json(value) is { } shaped: return shaped;
            case UUID uuid: return uuid.ToString();
            case Date d: return d.format();
            case Datetime dt: return FormatJsonDateTime(dt);
            case Time t: return t.toString();
            case Map<string, object> map:
                CheckKeys(map);
                if (!visiting.Add(map)) throw Cycle();
                var m = new Dictionary<string, object>(map.Count);
                foreach (var key in apexOrder ? map.keySet().Reverse() : map.keySet()) m[key ?? throw new JSONException("Unable to serialize a map with a null key.")] = ToPlain(map.get(key), visiting, suppressApexObjectNulls);
                visiting.Remove(map);
                return m;
            case IDictionary dictionary:
                CheckKeys(dictionary);
                if (!visiting.Add(dictionary)) throw Cycle();
                var mapped = new Dictionary<string, object>();
                var entries = new global::System.Collections.Generic.List<DictionaryEntry>();
                foreach (DictionaryEntry e in dictionary) entries.Add(e);
                if (apexOrder && dictionary is IApexCollection) entries.Reverse();
                foreach (DictionaryEntry entry in entries)
                {
                    mapped[MapKey(entry.Key, visiting, suppressApexObjectNulls) ?? "null"] = ToPlain(entry.Value, visiting, suppressApexObjectNulls);
                }

                visiting.Remove(dictionary);
                return mapped;
            case IEnumerable enumerable when value is not string:
                if (!visiting.Add(enumerable)) throw Cycle();
                var items = ((IEnumerable)Wide23CCompat.Shown(enumerable)).Cast<object>().Select(item => ToPlain(item, visiting, suppressApexObjectNulls)).ToList();
                visiting.Remove(enumerable);
                return items;
            default:
                if (IsJsonScalar(value)) return value;
                if (value.GetType().IsEnum) return value.ToString();
                return ToPlainApexObject(value, visiting, suppressApexObjectNulls);
        }
    }

    private static string FormatJsonDateTime(Datetime value) =>
        value.toDateTime().ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);

    private static bool IsJsonScalar(object value) =>
        value is string or bool or byte or sbyte or short or ushort or int or uint or long or ulong or float or double or decimal or char;

    private static string MapKey(object key, HashSet<object> visiting, bool suppressApexObjectNulls)
    {
        if (key == null) return "null";
        if (key is SObjectField or SObjectType) return key.ToString();
        var plain = ToPlain(key, visiting, suppressApexObjectNulls);
        if (plain is bool flag) return flag ? "true" : "false";
        return Convert.ToString(plain, CultureInfo.InvariantCulture);
    }

    private static object ToPlainApexObject(object value, HashSet<object> visiting, bool suppressApexObjectNulls)
    {
        JsonAccessRules.CheckSerialize(value.GetType());
        if (!value.GetType().IsValueType && !visiting.Add(value))
        {
            throw CycleIn(value);
        }

        try
        {
            var dict = new Dictionary<string, object>();
            const BindingFlags flags =
                BindingFlags.Instance |
                BindingFlags.Public |
                BindingFlags.NonPublic |
                BindingFlags.DeclaredOnly;
            var ordered = apexOrder && value.GetType().Assembly != typeof(JSON).Assembly;
            var levels = new global::System.Collections.Generic.List<global::System.Collections.Generic.List<string>>();
            global::System.Collections.Generic.Dictionary<int, Dictionary<string, object>> shadows = null;
            for (var type = value.GetType(); type != null && type != typeof(object); type = type.BaseType)
            {
                // Apex serializes none of the built-in exception state.
                if (type == typeof(global::System.Exception) || value is global::System.Exception && type.Assembly == typeof(JSON).Assembly)
                {
                    break;
                }
                var seen = ordered ? dict.Count : 0;
                foreach (var field in type.GetFields(flags))
                {
                    if (field.IsStatic || field.Name.Contains('<', StringComparison.Ordinal)) continue;
                    if (IsTransient(field)) continue;
                    if (dict.ContainsKey((field.Name == "ID" ? MxName(field) : JsonName(field.Name))))
                    {
                        if (ordered && keepShadowed)
                        {
                            var hidden = ToPlain(field.GetValue(value), visiting, suppressApexObjectNulls);
                            if (!(suppressApexObjectNulls && hidden == null))
                            {
                                shadows ??= new();
                                if (!shadows.TryGetValue(levels.Count, out var level)) shadows[levels.Count] = level = new();
                                level[(field.Name == "ID" ? MxName(field) : JsonName(field.Name))] = hidden;
                            }
                        }
                        continue;
                    }
                    var plain = ToPlain(field.GetValue(value), visiting, suppressApexObjectNulls);
                    if (suppressApexObjectNulls && plain == null) continue;
                    dict[(field.Name == "ID" ? MxName(field) : JsonName(field.Name))] = plain;
                }

                foreach (var prop in type.GetProperties(flags))
                {
                    if (!prop.CanRead || prop.GetIndexParameters().Length > 0) continue;
                    if (prop.GetMethod == null || prop.GetMethod.IsStatic) continue;
                    if (prop.Name.Contains('<', StringComparison.Ordinal)) continue;
                    if (IsTransient(prop) || dict.ContainsKey((prop.Name == "ID" ? MxName(prop) : JsonName(prop.Name)))) continue;
                    object propValue;
                    try { propValue = prop.GetValue(value); }
                    catch (Exception) { continue; }
                    var plain = ToPlain(propValue, visiting, suppressApexObjectNulls);
                    if (suppressApexObjectNulls && plain == null) continue;
                    dict[(prop.Name == "ID" ? MxName(prop) : JsonName(prop.Name))] = plain;
                }
                if (ordered) levels.Insert(0, dict.Keys.Skip(seen).Concat(shadows != null && shadows.TryGetValue(levels.Count, out var extra) ? extra.Keys : Enumerable.Empty<string>()).OrderByDescending(k => k, StringComparer.OrdinalIgnoreCase).ToList());
            }

            if (shadows != null) return WithShadows(dict, levels, shadows);

            if (ordered) return levels.SelectMany(l => l).ToDictionary(k => k, k => dict[k]);
            return dict;
        }
        finally
        {
            if (!value.GetType().IsValueType) visiting.Remove(value);
        }
    }

    // Members named after C# keywords carry a _kw suffix in generated code.
    private static string JsonName(string name) => name.Length > 3 && name.EndsWith("_kw", StringComparison.Ordinal) ? name[..^3] : name;

    private static string MxName(MemberInfo m) => (Attribute.GetCustomAttribute(m, typeof(MxJsonNameAttribute)) as MxJsonNameAttribute)?.Name ?? "ID";

    private static bool IsTransient(MemberInfo member) =>
        member.GetCustomAttributes(true).Any(attribute =>
        {
            var name = attribute.GetType().Name;
            return name is "Transient" or "TransientAttribute";
        });

    private static object FromElement(JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                var map = new Map<string, object>();
                foreach (var prop in element.EnumerateObject())
                {
                    if (map.Count > 0 && map.containsKey(prop.Name)) NoteRepeatedKey(map, prop.Name);
                    map.put(prop.Name, FromElement(prop.Value));
                }
                return map;
            case JsonValueKind.Array:
                var list = new List<object>();
                foreach (var item in element.EnumerateArray()) list.add(FromElement(item));
                return list;
            case JsonValueKind.String: return Wide6ECompat.JsonText(element);
            case JsonValueKind.Number:
                if (element.TryGetInt32(out var i)) return i;
                if (element.TryGetInt64(out var l)) return l;
                return keepExponents ? Wide15ADecimal.JsonNumber(element) : element.GetDecimal();
            case JsonValueKind.True: return true;
            case JsonValueKind.False: return false;
            default: return null;
        }
    }
}

public class JSONGenerator
{
    private readonly bool pretty;
    private readonly List<Container> stack = new();
    private IJsonNode root;
    private string pendingName;
    private bool closed;

    public JSONGenerator() : this(false) { }

    public JSONGenerator(bool pretty)
    {
        this.pretty = pretty;
    }

    public void close()
    {
        if (closed) return;
        while (stack.Count > 0)
        {
            if (stack[stack.Count - 1].IsObject) writeEndObject();
            else writeEndArray();
        }

        closed = true;
    }

    public bool isClosed() => closed;

    public string getAsString()
    {
        close();
        return root == null ? string.Empty : root.Render(pretty, 0);
    }

    public void writeStartObject()
    {
        EnsureOpen();
        var node = new ObjectNode();
        Attach(node);
        stack.Add(new Container(node, true));
    }

    public void writeEndObject()
    {
        EnsureOpen();
        if (stack.Count == 0 || !stack[stack.Count - 1].IsObject)
        {
            throw new JSONException("Cannot write end of object in the current JSON generator context");
        }

        if (pendingName != null)
        {
            throw new JSONException("Cannot end object while a field name is waiting for a value");
        }

        stack.RemoveAt(stack.Count - 1);
    }

    public void writeStartArray()
    {
        EnsureOpen();
        var node = new ArrayNode();
        Attach(node);
        stack.Add(new Container(node, false));
    }

    public void writeEndArray()
    {
        EnsureOpen();
        if (stack.Count == 0 || stack[stack.Count - 1].IsObject)
        {
            throw new JSONException("Cannot write end of array in the current JSON generator context");
        }

        stack.RemoveAt(stack.Count - 1);
    }

    public void writeFieldName(string name)
    {
        EnsureOpen();
        if (stack.Count == 0 || !stack[stack.Count - 1].IsObject)
        {
            throw new JSONException("Field names can only be written inside a JSON object");
        }

        if (pendingName != null)
        {
            throw new JSONException("Cannot write a field name before the previous field value");
        }

        if (name == null)
        {
            throw new JSONException("Field name cannot be null");
        }

        pendingName = name;
    }

    public void writeString(string value) => WriteRaw(value == null ? "null" : Quote(value));
    public void writeBoolean(bool value) => WriteRaw(value ? "true" : "false");
    public void writeNull() => WriteRaw("null");
    public void writeNumber(int value) => WriteRaw(value.ToString(global::System.Globalization.CultureInfo.InvariantCulture));
    public void writeNumber(long value) => WriteRaw(value.ToString(global::System.Globalization.CultureInfo.InvariantCulture));
    public void writeNumber(double value) => WriteRaw(FormatDouble(value));
    public void writeNumber(decimal value) => WriteRaw(value.ToString(global::System.Globalization.CultureInfo.InvariantCulture));
    public void writeNumber(object value)
    {
        value = ApexBoxing.Unbox(value);
        if (value == null)
        {
            writeNull();
            return;
        }

        switch (value)
        {
            case int i: writeNumber(i); break;
            case long l: writeNumber(l); break;
            case short s: writeNumber(s); break;
            case byte b: writeNumber(b); break;
            case decimal d: WriteRaw(Wide15ADecimal.TextOf(value) ?? DoubleDecimal.Text(d)); break;
            case double db: writeNumber(db); break;
            case float f: writeNumber((double)f); break;
            default:
                writeNumber(Convert.ToDecimal(value, global::System.Globalization.CultureInfo.InvariantCulture));
                break;
        }
    }

    public void writeDate(Date value) => writeString(value == null ? null : value.format());
    public void writeDateTime(Datetime value) => writeString(value == null ? null : FormatDateTime(value));
    public void writeTime(Time value) => writeString(value == null ? null : value.toString());
    public void writeId(ID value) => writeString(value == null ? null : value.toString());
    public void writeBlob(Blob value) => writeString(value == null ? null : Convert.ToBase64String(value.bytes()));

    public void writeObject(object value)
    {
        EnsureOpen();
        WriteGenerated(value);
    }

    public void writeStringField(string name, string value)
    {
        writeFieldName(name);
        writeString(value);
    }

    public void writeBooleanField(string name, bool value)
    {
        writeFieldName(name);
        writeBoolean(value);
    }

    public void writeNumberField(string name, int value)
    {
        writeFieldName(name);
        writeNumber(value);
    }

    public void writeNumberField(string name, long value)
    {
        writeFieldName(name);
        writeNumber(value);
    }

    public void writeNumberField(string name, double value)
    {
        writeFieldName(name);
        writeNumber(value);
    }

    public void writeNumberField(string name, decimal value)
    {
        writeFieldName(name);
        writeNumber(value);
    }

    public void writeNumberField(string name, object value)
    {
        writeFieldName(name);
        writeNumber(value);
    }

    public void writeNullField(string name)
    {
        writeFieldName(name);
        writeNull();
    }

    public void writeObjectField(string name, object value)
    {
        writeFieldName(name);
        writeObject(value);
    }

    public void writeDateField(string name, Date value)
    {
        writeFieldName(name);
        writeDate(value);
    }

    public void writeDateTimeField(string name, Datetime value)
    {
        writeFieldName(name);
        writeDateTime(value);
    }

    public void writeTimeField(string name, Time value)
    {
        writeFieldName(name);
        writeTime(value);
    }

    public void writeIdField(string name, ID value)
    {
        writeFieldName(name);
        writeId(value);
    }

    public void writeBlobField(string name, Blob value)
    {
        writeFieldName(name);
        writeBlob(value);
    }

    private void WriteGenerated(object value)
    {
        value = ApexBoxing.Unbox(value);
        switch (value)
        {
            case null:
                writeNull();
                return;
            case string s:
                writeString(s);
                return;
            case bool b:
                writeBoolean(b);
                return;
            case Wide15ANumber n: WriteRaw(n.ToString()); return;
            case int or long or short or byte or decimal or double or float:
                writeNumber(value);
                return;
            case Date d:
                writeDate(d);
                return;
            case Datetime dt:
                writeDateTime(dt);
                return;
            case Time t:
                writeTime(t);
                return;
            case ID id:
                writeId(id);
                return;
            case Blob blob:
                writeBlob(blob);
                return;
            case SObject sobj:
                WriteGenerated(JSON.deserializeUntyped(JSON.serialize(sobj)));
                return;
            case Map<string, object> map:
                writeStartObject();
                foreach (var key in map.keySet())
                {
                    writeFieldName(key);
                    WriteGenerated(map.get(key));
                }

                writeEndObject();
                return;
        }

        if (value is global::System.Collections.IDictionary dictionary)
        {
            writeStartObject();
            foreach (global::System.Collections.DictionaryEntry entry in dictionary)
            {
                writeFieldName(Convert.ToString(entry.Key));
                WriteGenerated(entry.Value);
            }

            writeEndObject();
            return;
        }

        if (value is global::System.Collections.IEnumerable enumerable and not string)
        {
            writeStartArray();
            foreach (var item in enumerable)
            {
                WriteGenerated(item);
            }

            writeEndArray();
            return;
        }

        WriteGenerated(JSON.deserializeUntyped(JSON.serialize(value)));
    }

    private void WriteRaw(string raw)
    {
        EnsureOpen();
        Attach(new RawNode(raw));
    }

    private void Attach(IJsonNode node)
    {
        if (stack.Count == 0)
        {
            if (root != null)
            {
                throw new JSONException("JSON generator already has a root value");
            }

            root = node;
            return;
        }

        var current = stack[stack.Count - 1];
        if (current.IsObject)
        {
            if (pendingName == null)
            {
                throw new JSONException("Cannot write a value inside a JSON object without a field name");
            }

            ((ObjectNode)current.Node).Fields.Add((pendingName, node));
            pendingName = null;
            return;
        }

        ((ArrayNode)current.Node).Items.Add(node);
    }

    private void EnsureOpen()
    {
        if (closed)
        {
            throw new JSONException("Cannot write to a closed JSON generator");
        }
    }

    private static string Quote(string value) => JsonSerializer.Serialize(value, DoubleFormat.Options);

    private static string FormatDouble(double value)
    {
        if (double.IsNaN(value) || double.IsInfinity(value))
        {
            throw new JSONException("Cannot write a non-finite JSON number");
        }

        return value.ToString("G17", global::System.Globalization.CultureInfo.InvariantCulture);
    }

    private static string FormatDateTime(Datetime value) =>
        value.toDateTime().ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", global::System.Globalization.CultureInfo.InvariantCulture);

    private sealed class Container
    {
        public Container(IJsonNode node, bool isObject)
        {
            Node = node;
            IsObject = isObject;
        }

        public bool IsObject { get; }
        public IJsonNode Node { get; }
    }

    private interface IJsonNode
    {
        bool IsScalar { get; }
        string Render(bool pretty, int indent);
    }

    private sealed class RawNode : IJsonNode
    {
        private readonly string raw;
        public RawNode(string raw) { this.raw = raw; }
        public bool IsScalar => true;
        public string Render(bool pretty, int indent) => raw;
    }

    private sealed class ObjectNode : IJsonNode
    {
        public List<(string Name, IJsonNode Value)> Fields { get; } = new();
        public bool IsScalar => false;

        public string Render(bool pretty, int indent)
        {
            if (Fields.Count == 0) return pretty ? "{ }" : "{}";
            var builder = new global::System.Text.StringBuilder();
            builder.Append('{');
            for (var i = 0; i < Fields.Count; i++)
            {
                if (i > 0) builder.Append(',');
                if (pretty)
                {
                    builder.Append('\n');
                    builder.Append(' ', (indent + 1) * 2);
                }

                builder.Append(Quote(Fields[i].Name));
                builder.Append(pretty ? " : " : ":");
                builder.Append(Fields[i].Value.Render(pretty, indent + 1));
            }

            if (pretty)
            {
                builder.Append('\n');
                builder.Append(' ', indent * 2);
            }

            builder.Append('}');
            return builder.ToString();
        }
    }

    private sealed class ArrayNode : IJsonNode
    {
        public List<IJsonNode> Items { get; } = new();
        public bool IsScalar => false;

        public string Render(bool pretty, int indent)
        {
            if (Items.Count == 0) return pretty ? "[ ]" : "[]";
            var scalarsOnly = pretty && Items.TrueForAll(item => item.IsScalar);
            var builder = new global::System.Text.StringBuilder();
            builder.Append('[');
            if (scalarsOnly) builder.Append(' ');
            for (var i = 0; i < Items.Count; i++)
            {
                if (i > 0) builder.Append(pretty && scalarsOnly ? ", " : ",");
                if (pretty && !scalarsOnly)
                {
                    builder.Append('\n');
                    builder.Append(' ', (indent + 1) * 2);
                }

                builder.Append(Items[i].Render(pretty, indent + 1));
            }

            if (scalarsOnly) builder.Append(' ');
            if (pretty && !scalarsOnly)
            {
                builder.Append('\n');
                builder.Append(' ', indent * 2);
            }

            builder.Append(']');
            return builder.ToString();
        }
    }
}

public static class JSONSupport
{
    public static JSONGenerator createGenerator(bool pretty) => new(pretty);
}
