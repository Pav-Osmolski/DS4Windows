using System;
using System.Collections.Generic;
using System.Linq;
using DS4Windows;

namespace DS4WinWPF.DS4Forms;

internal enum OverviewCard { Feedback, AudioHaptics, Gyro, Audio, Levels, Microphone, Readings }

internal sealed class OverviewCardOrder
{
    private static readonly OverviewCard[] DefaultLeft =
        [OverviewCard.Feedback, OverviewCard.AudioHaptics, OverviewCard.Gyro, OverviewCard.Audio];
    private static readonly OverviewCard[] DefaultRight =
        [OverviewCard.Levels, OverviewCard.Microphone, OverviewCard.Readings];

    internal List<OverviewCard> Left { get; } = [];
    internal List<OverviewCard> Right { get; } = [];

    internal OverviewCardOrder(string saved)
    {
        var alreadyPlaced = new HashSet<OverviewCard>();
        string[] columns = saved?.Split('|');
        if (columns?.Length == 2)
        {
            ReadColumn(columns[0], Left, alreadyPlaced);
            ReadColumn(columns[1], Right, alreadyPlaced);
        }
        Left.AddRange(DefaultLeft.Where(alreadyPlaced.Add));
        Right.AddRange(DefaultRight.Where(alreadyPlaced.Add));
    }

    private static void ReadColumn(string saved, List<OverviewCard> column, HashSet<OverviewCard> alreadyPlaced)
    {
        foreach (string name in saved.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (Enum.TryParse(name, out OverviewCard card) && Enum.IsDefined(card) && alreadyPlaced.Add(card))
                column.Add(card);
        }
    }

    internal int ColumnOf(OverviewCard card) => Left.Contains(card) ? 0 : 1;

    internal void Place(OverviewCard card, int column, OverviewCard? anchor, bool insertAfter)
    {
        if (anchor == card)
            return;

        (ColumnOf(card) == 0 ? Left : Right).Remove(card);
        var destination = column == 0 ? Left : Right;
        int index = anchor is OverviewCard neighbor ? destination.IndexOf(neighbor) : -1;
        destination.Insert(index < 0 ? destination.Count : index + (insertAfter ? 1 : 0), card);
    }

    internal bool Move(OverviewCard card, int horizontal, int vertical, OverviewColumnMode mode, bool apply)
    {
        int column = ColumnOf(card);
        List<OverviewCard> current = column == 0 ? Left : Right;
        List<OverviewCard> other = column == 0 ? Right : Left;
        int index = current.IndexOf(card);
        if (horizontal != 0)
        {
            if (mode == OverviewColumnMode.OneColumn || column + horizontal is < 0 or > 1)
                return false;
            if (apply)
            {
                current.RemoveAt(index);
                other.Insert(Math.Min(index, other.Count), card);
            }
            return true;
        }

        int next = index + vertical;
        if (next >= 0 && next < current.Count)
        {
            if (apply)
                (current[index], current[next]) = (current[next], current[index]);
            return true;
        }
        if (mode != OverviewColumnMode.OneColumn || other.Count == 0 || column + vertical is < 0 or > 1)
            return false;
        // At the boundary in one-column mode, swap the last left and the first right card.
        int neighbor = vertical > 0 ? 0 : other.Count - 1;
        if (apply)
            (current[index], other[neighbor]) = (other[neighbor], current[index]);
        return true;
    }

    public override string ToString() => string.Join(",", Left) + "|" + string.Join(",", Right);
}
