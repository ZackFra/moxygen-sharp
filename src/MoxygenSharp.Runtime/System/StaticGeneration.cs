namespace Apex.System;

// Marks the start of each test so that classes reinitialize their static state on first use.
public static class StaticGeneration
{
    public static int Generation { get; private set; } = 1;

    public static void Next() => Generation++;
}
