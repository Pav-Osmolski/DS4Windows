#define NOMINMAX
#include <windows.h>
#include <evntrace.h>
#include <evntcons.h>
#include <tdh.h>
#include <wct.h>
#include <tlhelp32.h>
#include <algorithm>
#include <array>
#include <atomic>
#include <cstdint>
#include <cstdio>
#include <cstring>
#include <fstream>
#include <map>
#include <vector>
#include <string>
#include <thread>
using namespace std;
static long long tick(){LARGE_INTEGER v;QueryPerformanceCounter(&v);return v.QuadPart;}
static long long hz(){LARGE_INTEGER v;QueryPerformanceFrequency(&v);return v.QuadPart;}
static DWORD pid=0;
static atomic<DWORD> render(0),audio(0);
static atomic<bool> quit(false);
static bool test=false;
#include <future>
#include "MovementTiming.h"
static map<uintptr_t,pair<size_t,string>> mods;
static FILE* out=nullptr;
static FILE* chains=nullptr;
static FILE* frames=nullptr;
static size_t rejected=0,total=0,over=0;
static map<string,int> counts,stacks;
static map<ULONG,string> names;
static string ascii(wstring txt){
 string s;
 for(auto c:txt) s.push_back(c<128 && (isalnum((unsigned char)c)||c=='.'||c=='_'||c=='-')?char(c):'_');
 return s;
}
static GUID guid(const wchar_t* txt){GUID g={};if(FAILED(CLSIDFromString(txt,&g)))exit(9);return g;}
static const GUID dx=guid(L"{CA11C036-0102-4A2D-A6AD-F03CFED5D3C9}");
static const GUID rpc=guid(L"{6AD52B32-D609-4BE9-AE07-CE8DAE937E39}");
static const GUID au=guid(L"{AE4BD3BE-F36F-45B6-8D21-BDD6FB832853}");
static const GUID xa=guid(L"{1EE3ABDB-C1FC-4B43-9E56-11064ABBA866}");
static void modules(){
 HANDLE snapshot=CreateToolhelp32Snapshot(TH32CS_SNAPMODULE,pid);
 if(snapshot==INVALID_HANDLE_VALUE){printf("Module names unavailable %lu\n",GetLastError());return;}
 MODULEENTRY32 m={};m.dwSize=sizeof(m);
 if(Module32First(snapshot,&m)) do {
  string name=ascii(m.szModule);
  mods[reinterpret_cast<uintptr_t>(m.modBaseAddr)]={m.modBaseSize,name};
 }while(Module32Next(snapshot,&m));
 CloseHandle(snapshot);
}
static string stackOf(PEVENT_RECORD ev, bool &fromAudio){
 string s;
 for(USHORT e=0;e<ev->ExtendedDataCount;e++){
  auto &ex=ev->ExtendedData[e];
  if(ex.ExtType!=EVENT_HEADER_EXT_TYPE_STACK_TRACE64 || ex.DataSize<16)continue;
  auto addrs=reinterpret_cast<const uint64_t*>(ex.DataPtr);
  for(unsigned i=1;i<static_cast<unsigned>(ex.DataSize)/8U && i<=64;++i){
   uintptr_t a=addrs[i];auto it=mods.upper_bound(a);
   if(it==mods.begin())continue;
   --it;
   if(a-it->first>=it->second.first)continue;
   const string& n=it->second.second;
   if(_stricmp(n.c_str(),"audioses.dll")==0||_stricmp(n.c_str(),"mmdevapi.dll")==0||_stricmp(n.c_str(),"xaudio2_9.dll")==0)fromAudio=true;
   char offset[32];sprintf_s(offset,"+%llx",static_cast<unsigned long long>(a-it->first));
   if(!s.empty())s.push_back('|');
   s+=n;s+=offset;
  }
 }
 return s;
}
// Only retain explicitly selected WASAPI results and negotiation counters.
// The endpoint and client identifiers are local ordinal aliases. Neither
// raw identifiers, addresses, function strings nor audio leave this callback.
static FILE* results=nullptr;
static size_t decodeFailures=0;
static unsigned aliasOf(PEVENT_RECORD ev, const WCHAR *key, bool client) {
 static map<vector<BYTE>, unsigned> endpoints,clients;
 auto& table = client ? clients : endpoints;
 PROPERTY_DATA_DESCRIPTOR p{};
 p.PropertyName=reinterpret_cast<ULONGLONG>(key);
 p.ArrayIndex=ULONG_MAX;
 ULONG bytes=0;
 if(TdhGetPropertySize(ev,0,nullptr,1,&p,&bytes)!=ERROR_SUCCESS ||
    !bytes || bytes>1024 || (client && bytes!=sizeof(GUID))) return 0;
 vector<BYTE> data(bytes);
 if(TdhGetProperty(ev,0,nullptr,1,&p,bytes,data.data())!=ERROR_SUCCESS ||
    all_of(data.begin(),data.end(),[](BYTE b){return b==0;}))return 0;
 auto known=table.find(data);
 if(known!=table.end())return known->second;
 if(table.size()>=4096)return 0;
 return table.emplace(move(data),static_cast<unsigned>(table.size()+1)).first->second;
}
static void audioFields(PEVENT_RECORD ev, const TRACE_EVENT_INFO* info, ULONG bytes, const string& label, int stack) {
 static const char* const allow[]={
  "HResult","HResultInternal","originalHResult","HResultMapped","ErrorCode","hr","Status",
  "ShareMode","StreamFlags","NumberOfChannels","SampleRate","AvgBytesPerSec","ChannelMask",
  "ValidBitsPerSample","RequestedBufferDuration","RequestedPeriodicity","hnsBufferDuration",
  "hnsPeriodicity","Frames","ActualStreamState","GetBufferFailures","ReleaseBufferFailures",
  "ExpectedAlignmentFailure","ConsecutiveFailures","StreamType","MatchFormatRequested",
  "BufferSize","PeriodInFrames","DevicePeriod","RawStreamRequested","OffloadRequested"
 };
 const auto& head=ev->EventHeader;
 unsigned client=0,endpoint=0;
 string fields;
 if(info->TopLevelPropertyCount>128)return;
 for(ULONG i=0;i<info->TopLevelPropertyCount;i++){
  const auto& prop=info->EventPropertyInfoArray[i];
  if(!prop.NameOffset || prop.NameOffset>=bytes || (prop.Flags&(PropertyStruct|PropertyParamCount|PropertyParamLength)))continue;
  auto key=reinterpret_cast<const WCHAR*>(reinterpret_cast<const BYTE*>(info)+prop.NameOffset);
  auto type=prop.nonStructType.InType;
  if(type==TDH_INTYPE_GUID && !_wcsicmp(key,L"AudioClientGuidId")){client=aliasOf(ev,key,true);continue;}
  if(type==TDH_INTYPE_UNICODESTRING && !_wcsicmp(key,L"EndpointId")){endpoint=aliasOf(ev,key,false);continue;}
  if(!((type>=TDH_INTYPE_INT8 && type<=TDH_INTYPE_UINT64) || type==TDH_INTYPE_HEXINT32 || type==TDH_INTYPE_BOOLEAN))continue;
  auto name=ascii(key);
  if(none_of(begin(allow),end(allow),[&](const char* n){return !_stricmp(n,name.c_str());}))continue;
  PROPERTY_DATA_DESCRIPTOR p{};
  p.PropertyName=reinterpret_cast<ULONGLONG>(key);p.ArrayIndex=ULONG_MAX;
  ULONG size=0;
  uint64_t v=0;
  if(TdhGetPropertySize(ev,0,nullptr,1,&p,&size)!=ERROR_SUCCESS ||
     (size!=1 && size!=2 && size!=4 && size!=8) ||
     TdhGetProperty(ev,0,nullptr,1,&p,size,reinterpret_cast<BYTE*>(&v))!=ERROR_SUCCESS){
   ++decodeFailures;continue;
  }
  if(!fields.empty())fields+='|';
  fields+=name+"="+to_string(v);
 }
 if(client || endpoint || !fields.empty())
  fprintf(results,"%lld,%lu,%d,%s,%u,%u,%s\n",head.TimeStamp.QuadPart,head.ThreadId,stack,label.c_str(),client,endpoint,fields.c_str());
}

static const GUID clientProvider=guid(L"{6e7b1892-5288-5fe5-8f34-e3b0dc671fd2}");
static string title(PEVENT_RECORD ev,int stack){
 ULONG n=0;
 if(TdhGetEventInformation(ev,0,nullptr,nullptr,&n)!=ERROR_INSUFFICIENT_BUFFER || n>1000000)return "";
 vector<BYTE> storage(n);
 auto info=reinterpret_cast<TRACE_EVENT_INFO*>(storage.data());
 if(TdhGetEventInformation(ev,0,nullptr,info,&n)!=ERROR_SUCCESS)return "";
 auto str=[&](ULONG o){return o && o<n ? ascii(reinterpret_cast<WCHAR*>(storage.data()+o)):string();};
 auto label=str(info->EventNameOffset);
 if(label.empty())label=str(info->TaskNameOffset);
 if(ev->EventHeader.ProviderId==clientProvider)audioFields(ev,info,n,label,stack);
 return str(info->ProviderNameOffset)+"."+label;
}
static int stackId(const string &s){
 if(s.empty())return 0;
 auto found=stacks.find(s);if(found!=stacks.end())return found->second;
 if(stacks.size()>3000)return -1;
 int id=(int)stacks.size()+1;stacks[s]=id;fprintf(frames,"%d,%s\n",id,s.c_str());return id;
}
static void WINAPI receive(PEVENT_RECORD ev){
 const auto& h=ev->EventHeader;
 if(h.ProcessId!=pid){++rejected;return;}
 const auto &g=h.ProviderId;
 auto it=names.find(g.Data1);
 if(it==names.end())return;
 unsigned id=h.EventDescriptor.Id;
 if(g==dx && id!=42 && id!=43 && id!=55 && id!=56 && id!=178 && id!=179)return;
 if(g==rpc && id!=5 && id!=7 && id!=1)return;
 if(total>=200000){++over;return;}
 const string &tag=it->second;
 if(g==dx&&(id==42||id==55))render=h.ThreadId;
 string desc;
 bool isAudio=false;
 int si=0;
 if(g!=dx){
  string s=stackOf(ev,isAudio);

  if(g==rpc && !isAudio && !test)return;
  si=stackId(s);
  if(g==clientProvider)desc=title(ev,si);

  if(desc.find(".IAudioClient__Start")!=string::npos || desc.find(".IAudioClient__Stop")!=string::npos) audio=h.ThreadId;

 }
 unsigned op=0;
 // Only the procedure ordinal is needed. Skip addresses, endpoints, strings and arguments.
 if(g==rpc && id==5 && ev->UserDataLength>=20 && ev->UserData)memcpy(&op,static_cast<const BYTE*>(ev->UserData)+16,sizeof(op));
 ++total;counts[tag]++;
 fprintf(out,"%lld,%lu,%s,%u,%u,%u,%d,%d,%s\n",h.TimeStamp.QuadPart,h.ThreadId,tag.c_str(),id,h.EventDescriptor.Opcode,op,si,isAudio?1:0,desc.c_str());
}
struct Properties{
 EVENT_TRACE_PROPERTIES prop{};
 wchar_t name[128]{};
};
static ULONG enable(TRACEHANDLE session,const GUID &provider,vector<USHORT> ids,bool stack){
 struct IDF {BOOLEAN in;UCHAR reserved; USHORT count;USHORT ids[16];} idf{};
 idf.in=TRUE;idf.count=(USHORT)ids.size();copy(ids.begin(),ids.end(),idf.ids);
 EVENT_FILTER_DESCRIPTOR filters[2]={};
 filters[0]={reinterpret_cast<ULONGLONG>(&pid),sizeof(pid),EVENT_FILTER_TYPE_PID};
 filters[1]={reinterpret_cast<ULONGLONG>(&idf),static_cast<ULONG>(4+ids.size()*2),EVENT_FILTER_TYPE_EVENT_ID};
 ENABLE_TRACE_PARAMETERS p={};
 p.Version=ENABLE_TRACE_PARAMETERS_VERSION_2;
 p.EnableProperty=stack?EVENT_ENABLE_PROPERTY_STACK_TRACE:0;
 p.EnableFilterDesc=filters;p.FilterDescCount=ids.empty()?1:2;
 return EnableTraceEx2(session,&provider,EVENT_CONTROL_CODE_ENABLE_PROVIDER,TRACE_LEVEL_VERBOSE,~0ULL,0,1300,&p);
}
static BOOL CALLBACK findWindow(HWND w,LPARAM ptr){
 DWORD p=0;auto t=GetWindowThreadProcessId(w,&p);
 if(p==pid && (test||IsWindowVisible(w))){
  *reinterpret_cast<DWORD*>(ptr)=t;return FALSE;
 }
 return TRUE;
}
static void waitSample(HWCT handle,DWORD tid,char label){
 if(!tid)return;
 HANDLE th=OpenThread(THREAD_QUERY_LIMITED_INFORMATION,FALSE,tid);
 if(!th)return;
 if(GetProcessIdOfThread(th)!=pid){CloseHandle(th);return;}
 CloseHandle(th);
 WAITCHAIN_NODE_INFO nodes[WCT_MAX_NODE_COUNT]{};
 DWORD n=WCT_MAX_NODE_COUNT;BOOL cycle=FALSE;
 auto start=tick();
 BOOL ok=GetThreadWaitChain(handle,0,WCT_OUT_OF_PROC_FLAG,tid,&n,nodes,&cycle);
 auto err=ok?0:GetLastError();
 if(!ok)n=0;
 fprintf(chains,"%lld,%c,%lu,%lu,%ld,%lu,%lld,",start,label,tid,err,cycle,n,tick()-start);
 for(DWORD i=0;i<n;i++){
  auto& x=nodes[i];
  if(i)fputc('|',chains);
  fprintf(chains,"%u:%u",x.ObjectType,x.ObjectStatus);
  if(x.ObjectType==WctThreadType)fprintf(chains,":%lu",x.ThreadObject.ProcessId==pid?x.ThreadObject.ThreadId:0);
 }
 fputc('\n',chains);
}
static BOOL WINAPI stopWanted(DWORD){quit=true;return TRUE;}
int wmain(int argc,wchar_t** argv){
 if(argc!=4)return 1;
 pid=wcstoul(argv[1],nullptr,10);
 int seconds=_wtoi(argv[2]);if(seconds<2||seconds>90||!pid)return 2;
 wstring tag=argv[3];if(tag.empty()||tag.size()>45||tag.find_first_not_of(L"0123456789abcdefghijklmnopqrstuvwxyz-")!=wstring::npos)return 3;
 HANDLE process=OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION|SYNCHRONIZE,FALSE,pid);
 if(!process)return 4;
 WCHAR path[2048]={},self[2048]={};DWORD len=2048;
 if(!QueryFullProcessImageNameW(process,0,path,&len))return 5;
 GetModuleFileNameW(nullptr,self,2048);
 wstring exe(self);exe=exe.substr(0,exe.find_last_of(L'\\')+1)+L"TestWindow.exe";
 test=(_wcsicmp(path,exe.c_str())==0);
 if(!test){
  WCHAR expected[2048]={};

  const wchar_t* name=wcsrchr(path,L'\\');
  bool deathloop=name && !_wcsicmp(name+1,L"DEATHLOOP.exe");
  DWORD size=GetEnvironmentVariableW(deathloop?L"DS4W_DEATHLOOP_PATH":L"DS4W_PBZ_PATH",expected,2048);
  if(!size || size>=2048 || !name || (!deathloop && _wcsicmp(name+1,L"PBZ.exe")) || _wcsicmp(path,expected)){
   printf("Target not matched\n");
   return 6;
  }
 }
 modules();
 _wfopen_s(&out,(tag+L"-events.csv").c_str(),L"wx");
 _wfopen_s(&frames,(tag+L"-stacks.csv").c_str(),L"wx");
 _wfopen_s(&chains,(tag+L"-waits.csv").c_str(),L"wx");
 _wfopen_s(&results,(tag+L"-audio.csv").c_str(),L"wx");
 FILE* movement=nullptr;
 _wfopen_s(&movement,(tag+L"-movement.csv").c_str(),L"wx");
 if(!out||!frames||!chains||!results||!movement)return 7;
 fprintf(movement,"qpc,end_qpc,event,count\n");
 fprintf(results,"qpc,tid,stack,event,client,endpoint,fields\n");
 fprintf(out,"qpc,tid,kind,id,opcode,operation,stack,audio,description\n");
 fprintf(frames,"id,modules\n");fprintf(chains,"qpc,role,tid,error,cycle,depth,cost,chain\n");
 auto name=L"PavPBZ164-"+to_wstring(GetCurrentProcessId());
 TRACEHANDLE session=0;
 Properties prop;auto& cfg=prop.prop;
 cfg.Wnode.BufferSize=sizeof(prop);cfg.Wnode.Flags=WNODE_FLAG_TRACED_GUID;cfg.Wnode.ClientContext=1;
 cfg.LogFileMode=EVENT_TRACE_REAL_TIME_MODE|EVENT_TRACE_USE_PAGED_MEMORY;
 cfg.BufferSize=64;cfg.MinimumBuffers=8;cfg.MaximumBuffers=64;cfg.FlushTimer=1;cfg.LoggerNameOffset=sizeof(EVENT_TRACE_PROPERTIES);
 auto code=StartTraceW(&session,name.c_str(),&cfg);
 if(code!=ERROR_SUCCESS){printf("StartTrace failed %lu\n",code);return 8;}
 EVENT_TRACE_LOGFILEW log={};log.LoggerName=name.data();
 log.ProcessTraceMode=PROCESS_TRACE_MODE_EVENT_RECORD|PROCESS_TRACE_MODE_REAL_TIME|PROCESS_TRACE_MODE_RAW_TIMESTAMP;
 log.EventRecordCallback=receive;
 TRACEHANDLE reader=OpenTraceW(&log);
 if(reader==INVALID_PROCESSTRACE_HANDLE){printf("Reader failed %lu\n",GetLastError());ControlTraceW(session,nullptr,&cfg,EVENT_TRACE_CONTROL_STOP);return 10;}
 SetConsoleCtrlHandler(stopWanted,TRUE);
 auto add=[&](const GUID &g,const string& s,vector<USHORT> ids,bool stack){
  names[g.Data1]=s;
  auto rc=enable(session,g,ids,stack);
  if(rc)printf("Enable %s error %lu\n",s.c_str(),rc);
 };
 add(dx,"dxgi",{42,43,55,56},false);
 add(rpc,"rpc",{1,5,7},true);if(test) add(au,"audio",{},true);add(xa,"xaudio",{},true);
 add(clientProvider,"6e7b1892",{},true);
 thread consume([&](){ULONG ec=ProcessTrace(&reader,1,nullptr,nullptr);if(ec)printf("ProcessTrace status %lu\n",ec);});
 DWORD mainTid=0;
 EnumWindows(findWindow,reinterpret_cast<LPARAM>(&mainTid));
 HWCT wct=OpenThreadWaitChainSession(0,nullptr);
 atomic<bool> done(false);
 promise<DWORD> registered;
 auto status=registered.get_future();
 thread mouse([&](){
  MovementTiming observer(movement,pid,hz());
  bool ok=observer.open();
  registered.set_value(ok?0:std::max<DWORD>(GetLastError(),1));
  if(ok)observer.run(done);
 });
 auto error=status.get();
 if(error)printf("Raw Input unavailable %lu\n",error);
 long long start=tick(),freq=hz();
 printf("ready pid=%lu tid=%lu qpc=%lld hz=%lld count=%zu test=%d\n",pid,mainTid,start,freq,mods.size(),test?1:0);fflush(stdout);
 if(test){
  HANDLE e=OpenEventW(EVENT_MODIFY_STATE,FALSE,(L"Local\\PavTimingReady"+to_wstring(pid)).c_str());
  if(e){SetEvent(e);CloseHandle(e);}
 }
 while(!quit && tick()<start+seconds*freq && WaitForSingleObject(process,0)==WAIT_TIMEOUT){
  DWORD p=0;auto tid=GetWindowThreadProcessId(GetForegroundWindow(),&p);
  if(p==pid)mainTid=tid;
  if(wct){
   auto r=render.load(),a=audio.load();
   waitSample(wct,mainTid,'W');
   if(r!=mainTid)waitSample(wct,r,'R');
   if(a!=mainTid && a!=r)waitSample(wct,a,'A');
  }
  if(GetFileAttributesW((tag+L".finish").c_str())!=INVALID_FILE_ATTRIBUTES)break;
  Sleep(320);
 }
 done=true;
 mouse.join();
 fclose(movement);
 if(wct)CloseThreadWaitChainSession(wct);
 ULONG stop=ControlTraceW(session,nullptr,&cfg,EVENT_TRACE_CONTROL_STOP);
 if(stop)CloseTrace(reader);
 consume.join();if(!stop)CloseTrace(reader);
 printf("finish qpc=%lld stop=%lu events=%zu rejected=%zu over=%zu lost=%lu rtLost=%lu stacks=%zu\n",tick(),stop,total,rejected,over,cfg.EventsLost,cfg.RealTimeBuffersLost,stacks.size());
 for(auto &pair:counts)printf("%s=%d ",pair.first.c_str(),pair.second);
 printf("\n");printf("audioDecodeFailures=%zu\n",decodeFailures);fclose(results);fclose(out);fclose(chains);fclose(frames);CloseHandle(process);
 return stop==0?0:11;
}
