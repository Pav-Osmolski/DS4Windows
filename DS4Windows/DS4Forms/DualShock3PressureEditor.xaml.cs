using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using DS4Windows;
using DS4WinWPF.DS4Forms.ViewModels;

namespace DS4WinWPF.DS4Forms;

public partial class DualShock3PressureEditor : UserControl
{
    private record Choice(DS4Controls Control, string Label);
    private record RuleRow(DualShock3PressureRule Rule, string Description);

    public DualShock3PressureEditor()
    {
        InitializeComponent();
        TargetBox.ItemsSource = Choices(DualShock3OutputReport.PressureControls, "All pressure buttons");
        FirstBox.ItemsSource = Choices(DualShock3PressureSource.ModifierControls, "None");
        SecondBox.ItemsSource = FirstBox.ItemsSource;
        AxisBox.ItemsSource = Choices(DualShock3PressureSource.AxisControls);
        TargetBox.SelectedValue = DS4Controls.Cross;
        FirstBox.SelectedIndex = SecondBox.SelectedIndex = AxisBox.SelectedIndex = 0;
    }

    private ProfileSettingsViewModel Profile => DataContext as ProfileSettingsViewModel;

    private static Choice[] Choices(DS4Controls[] controls, string none = null) =>
        (none == null ? Enumerable.Empty<Choice>() : [new Choice(DS4Controls.None, none)])
        .Concat(controls.Select(control => new Choice(control, Label(control)))).ToArray();

    private static string Label(DS4Controls control) => control switch
    {
        DS4Controls.DpadUp => "D-pad up",
        DS4Controls.DpadDown => "D-pad down",
        DS4Controls.DpadLeft => "D-pad left",
        DS4Controls.DpadRight => "D-pad right",
        DS4Controls.BLP => "Left back button",
        DS4Controls.BRP => "Right back button",
        DS4Controls.FnL => "Left Fn",
        DS4Controls.FnR => "Right Fn",
        DS4Controls.SideL => "Left side button",
        DS4Controls.SideR => "Right side button",
        DS4Controls.LXNeg => "Left stick left",
        DS4Controls.LXPos => "Left stick right",
        DS4Controls.LYNeg => "Left stick up",
        DS4Controls.LYPos => "Left stick down",
        DS4Controls.RXNeg => "Right stick left",
        DS4Controls.RXPos => "Right stick right",
        DS4Controls.RYNeg => "Right stick up",
        DS4Controls.RYPos => "Right stick down",
        _ => control.ToString(),
    };

    private void OnProfileChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (RuleList != null) Refresh();
    }

    private void Refresh(int selection = -1)
    {
        RuleList.ItemsSource = Profile?.DualShock3PressureRules.Select(rule => new RuleRow(rule, Describe(rule))).ToArray();
        RuleList.SelectedIndex = selection;
        UpdateButton.IsEnabled = RemoveButton.IsEnabled = RuleList.SelectedIndex >= 0;
    }

    private static string Describe(DualShock3PressureRule rule)
    {
        var modifiers = new[] { rule.Modifier, rule.SecondModifier }.Where(button => button != DS4Controls.None);
        string chord = string.Join(" + ", modifiers.Select(Label));
        string target = rule.Target == DS4Controls.None ? "All pressure buttons" : Label(rule.Target);
        string effect = rule.Mode switch
        {
            DualShock3PressureMode.Axis => $"{Label(rule.Axis)} × {rule.Percent}%",
            DualShock3PressureMode.Adjust => $"{rule.Percent:+0;-0;0}% on press",
            _ => $"{rule.Percent}%",
        };
        return chord.Length == 0 ? $"{target}  •  {effect}" : $"{target}  •  {chord}  •  {effect}";
    }

    private void OnRuleSelected(object sender, SelectionChangedEventArgs e)
    {
        if (UpdateButton == null || RemoveButton == null) return;
        bool selected = RuleList.SelectedItem is RuleRow;
        UpdateButton.IsEnabled = RemoveButton.IsEnabled = selected;
        if (RuleList.SelectedItem is not RuleRow row) return;
        TargetBox.SelectedValue = row.Rule.Target;
        FirstBox.SelectedValue = row.Rule.Modifier;
        SecondBox.SelectedValue = row.Rule.SecondModifier;
        ModeBox.SelectedIndex = (int)row.Rule.Mode;
        AxisBox.SelectedValue = row.Rule.Mode == DualShock3PressureMode.Axis ? row.Rule.Axis : DS4Controls.L2;
        PercentBox.Value = row.Rule.Percent;
    }

    private void OnModeChanged(object sender, SelectionChangedEventArgs e)
    {
        if (AxisPanel == null || PercentBox == null || PercentLabel == null) return;
        var mode = (DualShock3PressureMode)ModeBox.SelectedIndex;
        AxisPanel.Visibility = mode == DualShock3PressureMode.Axis ? Visibility.Visible : Visibility.Collapsed;
        PercentBox.Minimum = mode == DualShock3PressureMode.Adjust ? -100 : 0;
        PercentBox.Value = Math.Clamp(PercentBox.Value.GetValueOrDefault(100), PercentBox.Minimum.GetValueOrDefault(), 100);
        PercentLabel.Content = mode switch
        {
            DualShock3PressureMode.Axis => "Maximum (%)",
            DualShock3PressureMode.Adjust => "Adjustment (%)",
            _ => "Pressure (%)",
        };
    }

    private void OnAdd(object sender, RoutedEventArgs e) => Save(-1);
    private void OnUpdate(object sender, RoutedEventArgs e) => Save(RuleList.SelectedIndex);

    private void Save(int index)
    {
        if (Profile == null) return;
        var rules = Profile.DualShock3PressureRules.ToList();
        var rule = new DualShock3PressureRule(
            (DS4Controls)TargetBox.SelectedValue, (DualShock3PressureMode)ModeBox.SelectedIndex,
            (DS4Controls)FirstBox.SelectedValue, (DS4Controls)SecondBox.SelectedValue,
            AxisBox.SelectedValue is DS4Controls axis ? axis : DS4Controls.None,
            PercentBox.Value.GetValueOrDefault());
        if (!DualShock3PressureXml.IsValid(rule))
        {
            Status.Text = "Choose distinct modifiers. Adjust on press requires at least one modifier.";
            return;
        }
        if (index < 0)
        {
            if (rules.Count >= DualShock3PressureXml.MaximumRules)
            {
                Status.Text = "Remove a layer before adding another.";
                return;
            }
            index = rules.Count;
            rules.Add(rule);
        }
        else
            rules[index] = rule;
        Profile.DualShock3PressureRules = rules.ToArray();
        Status.Text = string.Empty;
        Refresh(index);
    }

    private void OnRemove(object sender, RoutedEventArgs e)
    {
        int index = RuleList.SelectedIndex;
        if (Profile == null || index < 0) return;
        Profile.DualShock3PressureRules = Profile.DualShock3PressureRules.Where((_, i) => i != index).ToArray();
        Status.Text = string.Empty;
        Refresh();
    }
}
