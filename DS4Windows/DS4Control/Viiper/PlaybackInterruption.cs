using System;
using System.Diagnostics;
using System.Text.Json;
using System.Threading;

namespace DS4Windows;

// One writer (the validated VIIPER read loop), one reader (session worker).
// A gap in a quiet game or a backed-up media stream is not evidence of
// a restart-related game stall. Never wait for the worker on the reader.
internal sealed class PlaybackFeedback
{
    private readonly long[] controls = new long[25];
    private int next;
    private long lastControl, lastMedia, healthySince, tenthMedia;
    private readonly long[] media = new long[10];
    private int mediaIndex;

    internal void Observe(byte type, in ViiperMediaTiming timing)
    {
        if (type is not (0x81 or 0x83 or 0x84)) return;
        long now = PlaybackRestartPolicy.Microseconds(Stopwatch.GetTimestamp());
        if (type == 0x81) Command(now);
        else Packet(now, !timing.Measured ||
            !timing.Expired && timing.QueueUs <= 20000 && timing.TransportUs <= 20000);
    }

    internal void Command(long now)
    {
        controls[next] = now;
        Volatile.Write(ref next, (next + 1) % controls.Length);
        Volatile.Write(ref lastControl, now);
    }

    internal void Packet(long now, bool fresh)
    {
        if (!fresh || now <= lastMedia || now - lastMedia > 100000)
            Volatile.Write(ref healthySince, fresh ? now : 0);
        else if (healthySince == 0) Volatile.Write(ref healthySince, now);
        media[mediaIndex] = now;
        mediaIndex = (mediaIndex + 1) % media.Length;
        Volatile.Write(ref tenthMedia, media[mediaIndex]);
        Volatile.Write(ref lastMedia, now);
    }

    internal bool Interrupted(long now)
    {
        long last = Volatile.Read(ref lastControl);
        long first = Volatile.Read(ref controls[Volatile.Read(ref next)]);
        long recent = Volatile.Read(ref lastMedia);
        long since = Volatile.Read(ref healthySince);
        return first > 0 && first <= last && last - first <= 1000000 &&
            now - last is >= 750000 and < 2000000 &&
            recent <= now && now - recent <= 100000 &&
            since > 0 && now - since >= 500000 && Volatile.Read(ref tenthMedia) >= now - 500000 &&
            last == Volatile.Read(ref lastControl);
    }
}

// A burst arms observation only. A steady USB interface can serve hundreds
// of short Windows sessions. A burst by itself must never raise the banner.
// Require the same client, two dense windows, foreground time, and a
// simultaneous loss of established control traffic with live media.
internal sealed class PlaybackInterruption(int pid, int session, long confirmed)
{
    private readonly long[] stops = new long[512];
    private int count;
    private long start, foregroundSince, lastCheck;
    private bool persistent, cancelled;
    internal int Pid => pid;

    internal static bool TryArm(ref PlaybackInterruption incident, PlaybackRestartPolicy policy,
        int owner, int id, long at)
    {
        if (owner <= 0 || id <= 0 || !policy.Candidate(at) ||
            incident != null && !incident.Expired(at)) return false;
        incident = new PlaybackInterruption(owner, id, at);
        return true;
    }

    internal void State(int owner, int id, PlaybackSessions.Kind kind, long at)
    {
        if (kind is PlaybackSessions.Kind.Exclusive or PlaybackSessions.Kind.Error or PlaybackSessions.Kind.Removed ||
            owner == pid && (id != session || kind is PlaybackSessions.Kind.Expired or PlaybackSessions.Kind.Disconnected) ||
            owner != pid && kind == PlaybackSessions.Kind.Active)
            cancelled = true;
        if (cancelled || owner != pid || at < confirmed) return;
        if (kind == PlaybackSessions.Kind.Active) start = at;
        if (kind != PlaybackSessions.Kind.Inactive) return;
        if (start > 0 && at - start is > 0 and <= 100000)
            stops[count++ % stops.Length] = at;
        start = 0;
    }

    internal bool Expired(long now) => cancelled || now < confirmed || now - confirmed > 12000000 ||
        !persistent && now - confirmed > 2000000;

    internal bool Check(long now, int foreground, PlaybackFeedback feedback)
    {
        if (Expired(now)) return false;
        if (foreground != pid || now - lastCheck > 250000) foregroundSince = 0;
        if (foreground == pid && foregroundSince == 0) foregroundSince = now;
        lastCheck = now;
        if (now - confirmed < 1500000) return false;
        int recent = 0, prior = 0;
        for (int i = 0; i < Math.Min(count, stops.Length); ++i)
        {
            long age = now - stops[i];
            if (age is >= 0 and < 750000) ++recent;
            else if (age is >= 750000 and < 1500000) ++prior;
        }
        if (recent < 12 || prior < 12) return false;
        persistent = true;
        return foregroundSince != 0 && now - foregroundSince >= 650000 && feedback.Interrupted(now);
    }

    internal static bool FreshUsb(JsonElement snapshot, long now)
    {
        if (snapshot.ValueKind != JsonValueKind.Object ||
            !snapshot.TryGetProperty("speakerUsbLevels", out var rows) || rows.ValueKind != JsonValueKind.Array ||
            rows.GetArrayLength() is < 1 or > 128) return false;
        var row = rows[rows.GetArrayLength() - 1];
        return row.ValueKind == JsonValueKind.Array && row.GetArrayLength() == 6 &&
            row[1].ValueKind == JsonValueKind.Number && row[1].TryGetInt64(out var last) &&
            last > 0 && now - last is >= 0 and <= 100000;
    }
}
