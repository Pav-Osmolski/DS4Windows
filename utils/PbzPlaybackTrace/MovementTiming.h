#pragma once
#include <windows.h>
#include <cstdint>
#include <cstdio>

// One trace, one message-only window. Log relative mouse report counts only
// while the selected game is foreground. No coordinates, device identifiers,
// buttons or keys are retained. Raw Input includes some virtual mice too.
class MovementTiming {
    FILE* file;
    DWORD target;
    long long span;
    long long bucket = 0, first = 0, last = 0;
    unsigned count = 0;
    bool focused = false;
    HWND window = nullptr;

    void flush() {
        if (count)
            fprintf(file,"%lld,%lld,move,%u\n",first,last,count);
        first = last = 0;
        count = 0;
    }
    bool foreground() const {
        DWORD current = 0;
        GetWindowThreadProcessId(GetForegroundWindow(), &current);
        return current == target;
    }
    void sample(long long at, bool active, bool moved) {
        if (focused != active || at / span != bucket) flush();
        bucket = at / span;
        if (focused != active) {
            focused = active;
            fprintf(file,"%lld,%lld,%s,0\n",at,at,focused ? "focus" : "blur");
        }
        if (!active || !moved) return;
        if (!count) first = at;
        last = at;
        ++count;
    }
    static LRESULT CALLBACK handler(HWND w, UINT msg, WPARAM wp, LPARAM lp) {
        if (msg == WM_NCCREATE)
            SetWindowLongPtrW(w,GWLP_USERDATA,reinterpret_cast<LONG_PTR>(
                reinterpret_cast<CREATESTRUCTW*>(lp)->lpCreateParams));
        auto self = reinterpret_cast<MovementTiming*>(GetWindowLongPtrW(w,GWLP_USERDATA));
        if (msg == WM_INPUT && self && self->foreground()) {
            RAWINPUT packet{};
            UINT n = sizeof(packet);
            if (GetRawInputData(reinterpret_cast<HRAWINPUT>(lp), RID_INPUT, &packet, &n,
                                sizeof(RAWINPUTHEADER)) == sizeof(packet) &&
                packet.header.dwType == RIM_TYPEMOUSE &&
                !(packet.data.mouse.usFlags & MOUSE_MOVE_ABSOLUTE) &&
                (packet.data.mouse.lLastX || packet.data.mouse.lLastY)) {
                self->sample(tick(),true,true);
            }
        }
        return DefWindowProcW(w,msg,wp,lp);
    }
public:
    MovementTiming(FILE* stream, DWORD game, long long frequency)
      : file(stream), target(game), span(frequency / 50) {}
    bool open() {
        WNDCLASSW cls{};
        cls.lpfnWndProc = handler;
        cls.lpszClassName = L"DS4WInputTiming";
        cls.hInstance = GetModuleHandleW(nullptr);
        if (!RegisterClassW(&cls)) return false;
        window = CreateWindowExW(0,cls.lpszClassName,L"",0,0,0,0,0,HWND_MESSAGE,
                                 nullptr,cls.hInstance,this);
        if (!window) return false;
        RAWINPUTDEVICE mouse{1,2,RIDEV_INPUTSINK,window};
        return RegisterRawInputDevices(&mouse,1,sizeof(mouse)) != FALSE;
    }
    void run(std::atomic<bool>& done) {
        // The fixture exercises the same foreground gate without generating input.
        if (test) {
            long long t = tick() / span * span;
            sample(t,false,true);
            sample(t+1,true,true);
            sample(t+2,true,true);
            sample(t+3,false,true);
        }
        while (!done.load()) {
            MSG msg;
            for (int i = 0; i < 256 && PeekMessageW(&msg,nullptr,0,0,PM_REMOVE); ++i)
                DispatchMessageW(&msg);
            sample(tick(),foreground(),false);
            MsgWaitForMultipleObjectsEx(0,nullptr,20,QS_RAWINPUT,MWMO_INPUTAVAILABLE);
        }
        flush();
        DestroyWindow(window);
    }
};
