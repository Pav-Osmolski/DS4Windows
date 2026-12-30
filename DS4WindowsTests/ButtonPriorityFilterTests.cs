using DS4Windows;

namespace DS4WindowsTests;

[TestClass]
public sealed class ButtonPriorityFilterTests
{
    private readonly ButtonPriorityFilter filter = new();
    private readonly ButtonPrioritySettings pair = new(true);
    private readonly object session = new();

    [TestMethod]
    public void FirstPressWinsUntilReleasedThenHandsOffWithoutRepressing()
    {
        var raw = new DS4State { Circle = true };
        filter.Apply(raw, session, pair, 1);
        raw.Cross = true;
        var mapped = filter.Apply(raw, session, pair, 1);
        Assert.IsTrue(mapped.Circle && !mapped.Cross);
        Assert.IsTrue(raw.Circle && raw.Cross);

        raw.Circle = false;
        Assert.IsTrue(filter.Apply(raw, session, pair, 1).Cross);
        raw.Circle = true;
        mapped = filter.Apply(raw, session, pair, 1);
        Assert.IsTrue(mapped.Cross && !mapped.Circle);

        filter.Apply(new DS4State(), session, pair, 1);
        mapped = filter.Apply(raw, session, pair, 1);
        Assert.IsTrue(mapped.Cross && !mapped.Circle);
        var reverse = new ButtonPrioritySettings(true, DS4Controls.Circle, DS4Controls.Cross);
        mapped = filter.Apply(raw, session, reverse, 1);
        Assert.IsTrue(mapped.Circle && !mapped.Cross);
    }

    [TestMethod]
    public void EverySupportedButtonCanWinAndLoseWithoutChangingThePhysicalReport()
    {
        foreach (DS4Controls control in ButtonPrioritySettings.SupportedControls)
        {
            DS4Controls other = control == DS4Controls.Cross ? DS4Controls.Circle : DS4Controls.Cross;
            string fieldName = control is DS4Controls.L2 or DS4Controls.R2 ? control + "Btn" : control.ToString();
            var field = typeof(DS4State).GetField(fieldName)!;
            var raw = new DS4State { L2 = 80, R2 = 90, LX = 4, TouchButton = true };
            field.SetValue(raw, true);
            typeof(DS4State).GetField(other.ToString())!.SetValue(raw, true);
            var mapped = filter.Apply(raw, session, new(true, control, other), 1);
            Assert.IsTrue((bool)field.GetValue(mapped)!, fieldName);
            mapped = filter.Apply(raw, session, new(true, other, control), 1);
            Assert.IsFalse((bool)field.GetValue(mapped)!, fieldName);
            Assert.IsTrue((bool)field.GetValue(raw)!, fieldName);
            Assert.IsTrue(mapped.TouchButton && mapped.LX == 4);
        }
    }

    [TestMethod]
    public void TriggerThresholdControlsOwnershipAndLosingTravelIsFullySuppressed()
    {
        var triggers = new ButtonPrioritySettings(true, DS4Controls.L2, DS4Controls.R2);
        var raw = new DS4State { L2 = 25, L2Raw = 25, L2Btn = true, R2 = 26, R2Raw = 26, R2Btn = true };
        var mapped = filter.Apply(raw, session, triggers, 1);
        Assert.IsTrue(mapped.L2 == 0 && mapped.L2Raw == 0 && !mapped.L2Btn);
        Assert.IsTrue(mapped.R2 == 26 && mapped.R2Raw == 26 && mapped.R2Btn);
        raw.L2 = raw.L2Raw = 255;
        raw.R2 = raw.R2Raw = 102;
        mapped = filter.Apply(raw, session, triggers, 1);
        Assert.IsTrue(mapped.L2 == 0 && mapped.L2Raw == 0 && !mapped.L2Btn);
        Assert.AreEqual((byte)102, mapped.R2);
        raw.R2 = raw.R2Raw = 25;
        mapped = filter.Apply(raw, session, triggers, 1);
        Assert.IsTrue(mapped.L2 == 255 && mapped.L2Raw == 255 && mapped.L2Btn);
        Assert.IsTrue(mapped.R2 == 0 && mapped.R2Raw == 0 && !mapped.R2Btn);
        Assert.IsTrue(raw.R2 == 25 && raw.R2Raw == 25 && raw.R2Btn);
    }

    [TestMethod]
    public void OldWinnerDoesNotSurviveDeviceSessionProfileOrPairChanges()
    {
        var both = new DS4State { Circle = true, Cross = true };
        void HoldSecond()
        {
            // The second-only report must come from the same Joy-Con pair as the chord.
            filter.Apply(new DS4State { Circle = true, Switch2JoyConRawInputStatus = both.Switch2JoyConRawInputStatus },
                session, pair, 1);
            Assert.IsFalse(filter.Apply(both, session, pair, 1).Cross);
        }

        HoldSecond();
        Assert.IsTrue(new ButtonPriorityFilter().Apply(both, session, pair, 1).Cross);
        Assert.IsTrue(filter.Apply(both, new object(), pair, 1).Cross);
        HoldSecond();
        Assert.IsTrue(filter.Apply(both, session, pair, 2).Cross);
        HoldSecond();
        Assert.IsTrue(filter.Apply(both, session, pair with { }, 1).Cross);
        HoldSecond();
        both.Switch2JoyConRawInputStatus.PairEpoch++;
        Assert.IsTrue(filter.Apply(both, session, pair, 1).Cross);
        HoldSecond();
        Assert.AreSame(both, filter.Apply(both, session, new(false), 1));
        Assert.IsTrue(filter.Apply(both, session, pair, 1).Cross);
        Assert.AreSame(both, filter.Apply(both, session, new(true, DS4Controls.Circle, DS4Controls.Circle), 1));
        Assert.AreSame(both, filter.Apply(both, session, new(true, DS4Controls.LXNeg), 1));
    }
}
