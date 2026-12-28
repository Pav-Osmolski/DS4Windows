"""Summarize numeric Windows audio events by process-local client and caller."""
import csv
from collections import Counter


def summarize(file, stacks, ms, self_test=False):
    with file.open(encoding="utf-8-sig") as stream:
        rows = sorted(csv.DictReader(stream), key=ms)
    clients = {}
    formats, failures, errors = Counter(), Counter(), []
    starts = Counter()
    buffer_counts = []
    for event in rows:
        values = dict(token.split("=", 1) for token in event["fields"].split("|") if token)
        name, client = event["event"], event["client"]
        modules = stacks.get(event["stack"], "").lower()
        caller = "AkMotion" if "akmotion.dll+" in modules else "other"
        if name == "AudioClientInitialize":
            if client != "0":
                clients[client] = event["endpoint"]
            fmt = tuple(values.get(key, "?") for key in (
                "ShareMode", "StreamFlags", "NumberOfChannels", "SampleRate", "ChannelMask",
                "ValidBitsPerSample", "RequestedBufferDuration", "RequestedPeriodicity", "HResult"))
            formats[(caller, event["endpoint"], *fmt)] += 1
        endpoint = clients.get(client, event["endpoint"])
        if name == "AudioClientStop":
            buffer_counts.append((client, int(values.get("GetBufferFailures", 0)), int(values.get("ReleaseBufferFailures", 0))))
        if name == "AudioClientStart":
            starts[caller, endpoint, values.get("HResult", "?")] += 1
        for field, value in values.items():
            if "hresult" not in field.lower() and field.lower() != "hr":
                continue
            code = int(value) & 0xffffffff
            if not code & 0x80000000:
                continue
            key = (name, field, f"0x{code:08X}", caller, endpoint)
            failures[key] += 1
            errors.append((round(ms(event), 3), event["tid"], event["stack"], client, *key))
    print("WASAPI rows", len(rows), "endpoint numbers are local aliases. 0 = unknown.")
    print("Initializations by caller, endpoint, shared/exclusive (0/1), flags, channels, rate, mask, valid bits, requested duration/period in 100 ns, HRESULT")
    for fmt, count in formats.most_common(24):
        print(count, fmt)
    print("Starts by caller, endpoint and result", starts.most_common(24))
    print("Failure fields (one failed call can emit several events)", failures.most_common(24))
    print("Earliest failures by ms, thread, stack, client, event, field, result, caller and endpoint")
    for item in errors[:12]:
        print(item)
    print("Peak cumulative GetBuffer/ReleaseBuffer failures per client", max((v[1] for v in buffer_counts), default=0), max((v[2] for v in buffer_counts), default=0))
    if self_test:
        # This provider may emit just one detailed event per client.
        # Verify every individual error AND the client's cumulative counts.
        assert [get for _,get,_ in buffer_counts] == list(range(1,7))
        assert all(release == 0 for _,_,release in buffer_counts)
        assert sum(n for k,n in failures.items()
                   if k[:3] == ("Errors", "originalHResult", "0x88890006")) == 6
        assert any(k[:3] == ("AudioRenderClientGetBufferFailed", "HResult", "0x88890006") for k in failures)
        assert any(fmt[1] != "0" and int(fmt[4]) and int(fmt[5]) and fmt[-1] == "0" for fmt in formats)
        assert sum(n for k,n in starts.items() if k[1] != "0" and k[2] == "0") == 6
        print("Verified all six deliberate buffer failures and six successful starts.")
