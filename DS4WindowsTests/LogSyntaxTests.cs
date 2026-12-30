using DS4WinWPF.DS4Forms.Themes;
using K = DS4WinWPF.DS4Forms.Themes.LogSyntaxKind;

namespace DS4WindowsTests;

[TestClass]
public class LogSyntaxTests
{
    private static void Check(string message, params (K Kind, string Text)[] expected)
    {
        int end = 0;
        var actual = new List<(K, string)>();
        foreach (var token in LogSyntax.Tokenize(message))
        {
            Assert.IsTrue(token.Start >= end && token.Length > 0 && token.Start + token.Length <= message.Length);
            end = token.Start + token.Length;
            actual.Add((token.Kind, message[token.Start..end]));
        }
        CollectionAssert.AreEqual(expected, actual.ToArray());
    }

    [TestMethod]
    public void WriterStatisticsDistinguishLabelsFromValues()
    {
        Check("VIIPER DualSense writer stats: submitted=052885 written=52840 queueGapMaxMs=144.17 weak=False",
            (K.Entity, "VIIPER"), (K.Entity, "DualSense"),
            (K.Parameter, "submitted"), (K.Value, "052885"), (K.Parameter, "written"), (K.Value, "52840"),
            (K.Parameter, "queueGapMaxMs"), (K.Value, "144.17"), (K.Parameter, "weak"), (K.Constant, "False"));
    }

    [TestMethod]
    public void PlaybackCheckRecognisesControllerAndProcess()
    {
        Check("Controller 1 Bluetooth access check for playback PID 33016: NotObserved, protected before normal scan=True, retained=True.",
            (K.Entity, "Controller"), (K.Value, "1"), (K.Entity, "Bluetooth"), (K.Parameter, "PID"),
            (K.Value, "33016"), (K.Constant, "NotObserved"), (K.Parameter, "protected before normal scan"),
            (K.Constant, "True"), (K.Parameter, "retained"), (K.Constant, "True"));
        Check("PID 123: Open", (K.Parameter, "PID"), (K.Value, "123"), (K.Constant, "Open"));
    }

    [TestMethod]
    public void ConnectionAndErrorDetailsKeepWholeIdentifiers()
    {
        Check("DS4Windows v5.0.121 connected to DualSense Edge (AA:BB:CC:DD:EE:01) over USB/IP",
            (K.Entity, "DS4Windows"), (K.Value, "v5.0.121"), (K.Keyword, "connected"),
            (K.Entity, "DualSense Edge"), (K.Entity, "AA:BB:CC:DD:EE:01"), (K.Entity, "USB/IP"));
        Check("WARNING: 057E:2069 failed (0x88890004). System.IO.IOException",
            (K.Keyword, "WARNING"), (K.Entity, "057E:2069"), (K.Keyword, "failed"),
            (K.Value, "0x88890004"), (K.Storage, "System.IO.IOException"));
    }

    [TestMethod]
    public void WindowsFilesWithSpacesStopAtTheExtension()
    {
        Check(@"Loaded C:\Program Files (x86)\DS4Windows\DS4Windows.exe from C:\Data\my config.xml.",
            (K.Storage, @"C:\Program Files (x86)\DS4Windows\DS4Windows.exe"), (K.Storage, @"C:\Data\my config.xml"));
    }

    [TestMethod]
    public void RecognisesAllCurrentVirtualControllerOutputs()
    {
        foreach (var output in Enum.GetValues<DS4Windows.OutContType>())
        {
            if (!output.ToString().StartsWith("Viiper", StringComparison.Ordinal)) continue;
            var name = DS4Windows.OutContTypeCompatibility.ToDisplayName(output);
            Check($"output={output} ({name})", (K.Parameter, "output"), (K.Entity, output.ToString()), (K.Entity, name));
        }
    }

    [TestMethod]
    public void MetricsIncludeSignsDecimalsAndUnits()
    {
        Check("peak=-4.5 dB, 48 kHz, +0.1%, 120Hz and 1.75 ms; port = null",
            (K.Parameter, "peak"), (K.Value, "-4.5 dB"), (K.Value, "48 kHz"), (K.Value, "+0.1%"),
            (K.Value, "120Hz"), (K.Value, "1.75 ms"), (K.Parameter, "port"), (K.Constant, "null"));
    }

    [TestMethod]
    public void LiteralsAndCommentsNeverTokenizeTheirContents()
    {
        Check("profile=\"β // state=False\" 'test #1' // volume=90%\r\n# device=USB",
            (K.Parameter, "profile"), (K.String, "\"β // state=False\""), (K.String, "'test #1'"),
            (K.Comment, "// volume=90%"), (K.Comment, "# device=USB"));
        Check(@"https://example.org/path?mode=1#log, C:\Temp\profile.xml %APPDATA% $slot " +
              @"profile=Focusrite50",
            (K.Storage, "https://example.org/path?mode=1#log"), (K.Storage, @"C:\Temp\profile.xml"),
            (K.Variable, "%APPDATA%"), (K.Variable, "$slot"), (K.Parameter, "profile"), (K.Value, "Focusrite50"));
    }

    [TestMethod]
    public void OrdinaryTextAndPunctuationStayPlain()
    {
        Check(null);
        Check("");
        Check("Your controller's battery isn't low. Choose Settings > Components, then try again.");
        Check("Left / right: notification… 🎮");
        Check("Slot #3 ready.", (K.Value, "3"), (K.Keyword, "ready"));
    }

    [TestMethod]
    public void VerboseRowsHaveBoundedHighlighting()
    {
        var message = string.Concat(Enumerable.Repeat("a=2 ", 5000));
        Assert.AreEqual(128, LogSyntax.Tokenize(message).Count());
        Check(new string('a', 8192) + " error");
    }
}
