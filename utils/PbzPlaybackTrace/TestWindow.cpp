#define NOMINMAX
#include <windows.h>
#include <dxgi.h>
#include <d3d11.h>
#include <mmdeviceapi.h>
#include <audioclient.h>
#include <wrl/client.h>
#include <string>
#include <cstdio>
#include <thread>
using Microsoft::WRL::ComPtr;
static void mark(const char* s) {
 LARGE_INTEGER t;QueryPerformanceCounter(&t);
 printf("%lld,%s\n", t.QuadPart, s);fflush(stdout);
}
static void check(HRESULT h) {
 if(FAILED(h)){printf("Failed HRESULT %08x\n",static_cast<unsigned>(h));exit(2);}
}
int main(){
 check(CoInitializeEx(nullptr,COINIT_MULTITHREADED));
 HWND w=CreateWindowW(L"STATIC",L"PBZ timing check (hidden)",WS_POPUP,0,0,100,100,nullptr,nullptr,GetModuleHandleW(nullptr),nullptr);
 if(!w) return 3;
 ComPtr<ID3D11Device> d;ComPtr<ID3D11DeviceContext> ctx;ComPtr<IDXGISwapChain> sw;
 DXGI_SWAP_CHAIN_DESC desc={};desc.BufferCount=2;desc.BufferDesc.Width=100;desc.BufferDesc.Height=100;desc.BufferDesc.Format=DXGI_FORMAT_R8G8B8A8_UNORM;
 desc.BufferUsage=DXGI_USAGE_RENDER_TARGET_OUTPUT;desc.OutputWindow=w;desc.SampleDesc.Count=1;desc.Windowed=TRUE;desc.SwapEffect=DXGI_SWAP_EFFECT_DISCARD;
 check(D3D11CreateDeviceAndSwapChain(nullptr,D3D_DRIVER_TYPE_WARP,nullptr,0,nullptr,0,D3D11_SDK_VERSION,&desc,&sw,&d,nullptr,&ctx));
 ComPtr<IMMDeviceEnumerator> e;ComPtr<IMMDevice> dev;
 check(CoCreateInstance(__uuidof(MMDeviceEnumerator),nullptr,CLSCTX_INPROC_SERVER,IID_PPV_ARGS(&e)));
 check(e->GetDefaultAudioEndpoint(eRender,eMultimedia,&dev));
 HANDLE event=CreateEventW(nullptr,TRUE,FALSE,(L"Local\\PavTimingReady"+std::to_wstring(GetCurrentProcessId())).c_str());
 printf("pid=%lu tid=%lu\n",GetCurrentProcessId(),GetCurrentThreadId());mark("waiting");
 if(WaitForSingleObject(event,15000)!=WAIT_OBJECT_0) return 4;
 CloseHandle(event);
 ComPtr<IAudioClient> ac; check(dev->Activate(__uuidof(IAudioClient),CLSCTX_INPROC_SERVER,nullptr,(void**)ac.GetAddressOf()));
 WAVEFORMATEX* mix=nullptr;check(ac->GetMixFormat(&mix));
 check(ac->Initialize(AUDCLNT_SHAREMODE_SHARED,AUDCLNT_STREAMFLAGS_NOPERSIST,500000,0,mix,nullptr));
 CoTaskMemFree(mix);
 ComPtr<IAudioRenderClient> rc; check(ac->GetService(IID_PPV_ARGS(&rc)));
 UINT32 cap=0;check(ac->GetBufferSize(&cap));
 CRITICAL_SECTION l;InitializeCriticalSection(&l);
 for(int n=0;n<6;++n){
  check(ac->Reset());
  BYTE* p=nullptr;if(rc->GetBuffer(cap+1,&p)!=AUDCLNT_E_BUFFER_TOO_LARGE)return 7;check(rc->GetBuffer(cap,&p));check(rc->ReleaseBuffer(cap,AUDCLNT_BUFFERFLAGS_SILENT));
  mark("start");check(ac->Start());
  for(int i=0;i<8;++i){sw->Present(0,0);Sleep(19);}
  mark("stop");check(ac->Stop());
  if(n==2){
   HANDLE go=CreateEventW(nullptr,FALSE,FALSE,nullptr);
   std::thread other([&](){EnterCriticalSection(&l);SetEvent(go);Sleep(1100);LeaveCriticalSection(&l);});
   WaitForSingleObject(go,2000);mark("blocked");EnterCriticalSection(&l);LeaveCriticalSection(&l);mark("unblocked");
   other.join();CloseHandle(go);
  }
  for(int i=0;i<5;++i){sw->Present(0,0);Sleep(19);}
 }
 DeleteCriticalSection(&l);
 mark("done");Sleep(200);
 DestroyWindow(w);
 return 0;
}
