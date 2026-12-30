using System;
using System.Collections.Generic;

namespace DS4WinWPF.DS4Forms;

internal enum BannerTopic
{
    Recovery, Output, Hiding, AutoProfile, Calibration, Audio, Support, Capacity, Component, Confirmation, Playback
}

internal readonly record struct BannerKey(BannerTopic Topic, int Slot = -1);

internal sealed record BannerContent(string Message, ActionConfirmationKind Kind,
    string Label = null, Action Action = null);

// All mutations run on the UI dispatcher. A dismissed condition stays acknowledged
// until its producer clears it or supplies a different connection/incident.
internal sealed class BannerManager
{
    private sealed class Notice(BannerKey key, object identity, BannerContent content, long ready, long sequence)
    {
        internal readonly BannerKey Key = key;
        internal readonly object Identity = identity;
        internal readonly BannerContent Content = content;
        internal readonly long Ready = ready;
        internal readonly long Sequence = sequence;
        internal bool Acknowledged;
        internal bool Temporary => Key.Topic is BannerTopic.Confirmation or BannerTopic.Component or BannerTopic.Audio;
        internal int Priority => Key.Topic switch
        {
            BannerTopic.Recovery or BannerTopic.Output => 0,
            BannerTopic.Hiding or BannerTopic.AutoProfile => 1,
            BannerTopic.Calibration => 2,
            _ when Content.Kind == ActionConfirmationKind.Failure => 3,
            BannerTopic.Component or BannerTopic.Confirmation => 4,
            _ => 5
        };
    }

    private readonly Dictionary<BannerKey, Notice> pending = new();
    private readonly ActionConfirmationBanner view;
    private readonly Func<long> clock;
    internal event Action<BannerKey> Acknowledged;
    private Notice current;
    private long sequence;
    private bool canNavigate = true;

    internal BannerManager(ActionConfirmationBanner view, Func<long> clock = null)
    {
        this.view = view;
        this.clock = clock ?? (() => Environment.TickCount64);
        view.CloseRequested = Acknowledge;
    }

    internal bool Matches(BannerKey key, object identity) =>
        pending.TryGetValue(key, out var notice) && Equals(notice.Identity, identity);

    internal void Set(BannerKey key, object identity, BannerContent content, int delayMs = 0)
    {
        if (!Matches(key, identity))
            pending[key] = new Notice(key, identity, content, clock() + delayMs, ++sequence);
    }

    internal void Clear(BannerKey key) => pending.Remove(key);

    // A click acknowledges its notice before the asynchronous action runs.
    // Only offer a retry for the incident that initiated the failed action.
    internal void Retry(BannerKey key, object identity)
    {
        if (!pending.TryGetValue(key, out var notice) || !Equals(notice.Identity, identity)) return;
        notice.Acknowledged = false;
        Refresh(canNavigate);
    }

    internal void Notify(BannerTopic topic, BannerContent content)
    {
        Set(new(topic), new object(), content);
        Refresh(canNavigate);
    }

    private void Acknowledge()
    {
        if (current != null)
        {
            current.Acknowledged = true;
            Acknowledged?.Invoke(current.Key);
        }
        Refresh(canNavigate);
    }

    internal void Refresh(bool allowNavigation)
    {
        canNavigate = allowNavigation;
        long now = clock();
        Notice next = null;
        foreach (var notice in pending.Values)
        {
            if (notice.Acknowledged || now < notice.Ready) continue;
            // A delayed success is confusing after another operation has taken over.
            if (notice.Temporary && notice != current && now - notice.Ready >= 5000)
            {
                notice.Acknowledged = true;
                continue;
            }
            if (!allowNavigation && notice.Key.Topic is BannerTopic.Output or BannerTopic.Hiding
                or BannerTopic.AutoProfile or BannerTopic.Capacity or BannerTopic.Component or BannerTopic.Recovery or BannerTopic.Playback)
                continue;
            if (next == null || notice.Priority < next.Priority ||
                (notice.Priority == next.Priority && notice.Sequence < next.Sequence))
                next = notice;
        }

        if (next == current) return;
        if (current?.Temporary == true) current.Acknowledged = true;
        current = next;
        if (next == null)
            view.Dismiss();
        else
            view.Show(next.Content.Message, next.Content.Kind, next.Content.Label,
                next.Content.Action, persistent: !next.Temporary);
    }
}
