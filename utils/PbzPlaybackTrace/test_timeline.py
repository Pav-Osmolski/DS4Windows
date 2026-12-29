import tempfile
import unittest
from pathlib import Path
from timeline import timeline, read_pad


class Comparison(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.tag = Path(temp.name) / "deathloop-test"
        self.save(".txt", "ready pid=42 qpc=1000000 hz=1000000\n"
                  "finish qpc=3000000 stop=0 over=0 lost=0 rtLost=0\naudioDecodeFailures=0")
        self.save("-routes.txt", "ready mode=virtual\nfinish")
        self.save("-events.csv", "qpc,kind,id,description\n1100000,dxgi,42,\n"
                  "1200000,6e7b1892,0,Audio.IAudioClient__Stop\n2200000,dxgi,42,\n")
        self.save("-movement.csv", "qpc,event,count\n1120000,move,3\n")
        self.save("-sessions.csv", "qpc,qpcHz,endpoint,event,state,peak\n"
                  "1203000,1000000,virtual,Inactive,-1,-1\n")
        self.pad = self.save("-pad.csv", "# origin_qpc=900000, qpc_hz=1000000, duration_ms=1400, dropped=0\n"
                             "ms,stage,controller,a,b,c,d,sequence\n"
                             "0,ControllerMode,1,75,1,0,0,0\n"
                             "200,GameCpu,1,100,0,0,0,42\n"
                             "210,VirtualPadWritten,1,10,1,0,16,-1\n"
                             "225,PhysicalPad,1,10,2,1,8,1\n"
                             "230,TouchMouse,1,2,0,0,0,0\n"
                             "305,PlaybackSession,1,88,2,1,0,0\n"
                             "322,ViiperUsbRequest,1,2,0,0,0,51\n"
                             "325,ViiperPlayback,1,2,0,0,0,51\n")

    def save(self, suffix, text):
        file = self.tag.with_name(self.tag.name + suffix)
        file.write_text(text, encoding="utf-8")
        return file

    def test_clocks_and_counts(self):
        result = timeline(self.tag, self.pad)
        gap, = result["gaps_over_250_ms"]
        self.assertEqual(1100, gap["gap_ms"])
        for key, n in dict(viiper_reports=10, viiper_changes=0, viiper_drift_changes=1,
                           pad_touch_windows=1, touch_mouse_dispatches=2, mouse_reports=3,
                           usb_stop=1, backend_stopped=1, game_audio_stops=1, virtual_inactive=1).items():
            self.assertEqual(n, gap["nearby"][key])
        self.assertNotIn("app_virtual_inactive", result["totals"])
        rows, _ = read_pad(self.pad, 1000000, 1000000, 42, "virtual", 0, 2000)
        self.assertEqual(222, next(t for t, stage, *_ in rows if stage == "ViiperUsbRequest"))

    def test_reject_mismatched_runs(self):
        for origin, hz, pid, mode in [(1000000,1000000,43,"virtual"), (1000000,1000000,42,"gamepad"),
                                      (1000000,2000000,42,"virtual"), (3000000,1000000,42,"virtual")]:
            with self.assertRaises(ValueError):
                read_pad(self.pad, origin, hz, pid, mode, 0, 2000)

    def test_physical_route_without_app(self):
        self.save("-routes.txt", "ready mode=native\nfinish")
        result = timeline(self.tag)
        self.assertFalse(result["app_capture"])
        self.assertEqual("native", result["mode"])
        self.assertNotIn("usb_stop", result["totals"])

    def test_missing_route_confirmation_rejected(self):
        self.save("-routes.txt", "ready mode=gamepad\n")
        with self.assertRaises(ValueError):
            timeline(self.tag)


if __name__ == "__main__":
    unittest.main()
