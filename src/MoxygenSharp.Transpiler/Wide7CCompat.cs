using Microsoft.CodeAnalysis;

namespace MoxygenSharp.Transpiler;

internal static class Wide7CCompat
{
    // An Iterable<T> implementation also serves an interface's List<T> method.
    internal static bool IterableServesList(string impl, string required) =>
        impl.StartsWith("Iterable<") && required.StartsWith("List<") && impl[9..] == required[5..];

    // A String expression such as value.trim() instanceof Id tests whether the text is an Id.
    internal static bool TextTestedAsId(string fn, ITypeSymbol left) => fn == "IsId" && left?.SpecialType == SpecialType.System_String;
}
