namespace DS4WindowsTests;

// A missing first marker has index -1, which can satisfy an ordering
// assertion even after the operation it protects has been removed.
internal static class SourceTextAssertions
{
    internal static int RequiredIndexOf(this string source, string marker, int start = 0)
    {
        int index = source.IndexOf(marker, start, StringComparison.Ordinal);
        Assert.IsTrue(index >= 0, $"Missing source marker '{marker}' at or after {start}.");
        return index;
    }

    internal static int RequiredLastIndexOf(this string source, string marker)
    {
        int index = source.LastIndexOf(marker, StringComparison.Ordinal);
        Assert.IsTrue(index >= 0, $"Missing source marker '{marker}'.");
        return index;
    }
}
