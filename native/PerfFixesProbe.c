// PerfFixesProbe: a console-only diagnostic for Smorgasbord Perf Fixes ("perffix deadrefs native").
// It asks the game's own Mono which root still reaches removed entities, with the liveness walk Unity uses for
// Resources.UnloadUnusedAssets (mono_unity_liveness_*: precise, no depth limit). That walk marks objects in their
// headers, so while it runs the garbage collector is off and every other thread of the game is suspended; the marks are
// cleared before they resume. Nothing here allocates from a heap while they are suspended (VirtualAlloc only).
// Built without the Windows SDK or the C runtime: the few kernel32 calls are declared here, linked through an import
// library made from kernel32.def (see build_native.cmd).
#include <stdint.h>

typedef void *HANDLE;
typedef void *HMODULE;
typedef unsigned long DWORD;
typedef int BOOL;
typedef unsigned __int64 SIZE_T;
#define FALSE 0
#define INVALID_HANDLE_VALUE ((HANDLE)(intptr_t)-1)
#define TH32CS_SNAPTHREAD 0x00000004
#define THREAD_SUSPEND_RESUME 0x0002
#define THREAD_GET_CONTEXT 0x0008
#define MEM_COMMIT 0x00001000
#define MEM_RESERVE 0x00002000
#define MEM_RELEASE 0x00008000
#define PAGE_NOACCESS 0x01
#define PAGE_READWRITE 0x04
#define NULL ((void *)0)

typedef struct
{
    DWORD dwSize, cntUsage, th32ThreadID, th32OwnerProcessID;
    long tpBasePri, tpDeltaPri;
    DWORD dwFlags;
} THREADENTRY32;

__declspec(dllimport) HANDLE CreateToolhelp32Snapshot(DWORD flags, DWORD pid);
__declspec(dllimport) BOOL Thread32First(HANDLE snap, THREADENTRY32 *te);
__declspec(dllimport) BOOL Thread32Next(HANDLE snap, THREADENTRY32 *te);
__declspec(dllimport) HANDLE OpenThread(DWORD access, BOOL inherit, DWORD id);
__declspec(dllimport) DWORD SuspendThread(HANDLE h);
__declspec(dllimport) DWORD ResumeThread(HANDLE h);
__declspec(dllimport) BOOL CloseHandle(HANDLE h);
__declspec(dllimport) BOOL GetThreadContext(HANDLE h, void *ctx);
__declspec(dllimport) DWORD GetCurrentProcessId(void);
__declspec(dllimport) DWORD GetCurrentThreadId(void);
__declspec(dllimport) void *VirtualAlloc(void *addr, SIZE_T size, DWORD type, DWORD protect);
__declspec(dllimport) BOOL VirtualFree(void *addr, SIZE_T size, DWORD type);
__declspec(dllimport) HMODULE GetModuleHandleA(const char *name);
__declspec(dllimport) void *GetProcAddress(HMODULE m, const char *name);

#define TH32CS_SNAPMODULE 0x00000008
#define THREAD_QUERY_INFORMATION 0x0040
typedef struct
{
    void *BaseAddress, *AllocationBase;
    DWORD AllocationProtect;
    unsigned short PartitionId;
    SIZE_T RegionSize;
    DWORD State, Protect, Type;
} MEMORY_BASIC_INFORMATION;
typedef struct
{
    DWORD dwSize, th32ModuleID, th32ProcessID, GlblcntUsage, ProccntUsage;
    unsigned char *modBaseAddr;
    DWORD modBaseSize;
    HMODULE hModule;
    unsigned short szModule[256];
    unsigned short szExePath[260];
} MODULEENTRY32W;
__declspec(dllimport) SIZE_T VirtualQuery(const void *addr, MEMORY_BASIC_INFORMATION *mbi, SIZE_T len);
__declspec(dllimport) BOOL Module32FirstW(HANDLE snap, MODULEENTRY32W *me);
__declspec(dllimport) BOOL Module32NextW(HANDLE snap, MODULEENTRY32W *me);
unsigned __int64 __readgsqword(unsigned long offset);   // the compiler intrinsic (no intrin.h: it wants the Windows SDK)
#pragma intrinsic(__readgsqword)

#pragma function(memcpy, memset)
void *memcpy(void *d, const void *s, size_t n)
{
    unsigned char *a = (unsigned char *)d;
    const unsigned char *b = (const unsigned char *)s;
    while (n--) *a++ = *b++;
    return d;
}
void *memset(void *d, int v, size_t n)
{
    unsigned char *a = (unsigned char *)d;
    while (n--) *a++ = (unsigned char)v;
    return d;
}

typedef void *(*ReallocateArray)(void *ptr, int size, void *ud);
typedef void (*RegisterCb)(void **arr, int size, void *ud);
typedef void *(*allocate_struct_t)(void *filter, unsigned max_count, RegisterCb cb, void *ud, ReallocateArray ra);
typedef void (*calc_root_t)(void *root, void *state);
typedef void (*state_t)(void *state);
typedef void (*GFunc)(void *data, void *user);
typedef void (*foreach_t)(GFunc cb, void *user);
typedef void *(*ptr_ptr_t)(void *p);
typedef void (*add_icall_t)(const char *name, const void *fn);
typedef void (*void_t)(void);

static allocate_struct_t p_alloc;
static calc_root_t p_root;
static state_t p_statics;
static state_t p_finalize, p_free;
static foreach_t p_handles;
static ptr_ptr_t p_class_from_type, p_refl_type_get_type;
static add_icall_t p_icall;
static void_t p_gc_off, p_gc_on;

// ---- block arrays of the liveness walk: one reservation, committed as needed, released at the end ----
static char *arena;
static size_t arenaUsed, arenaCommitted;
static const size_t ArenaReserve = (size_t)16 << 30;
static int arenaFail;

static void *CbRealloc(void *ptr, int size, void *ud)
{
    (void)ud;
    if (size <= 0) return NULL;   // a free: all of it goes at the end
    size_t need = ((size_t)size + 15) & ~(size_t)15;
    if (arenaUsed + need > arenaCommitted)
    {
        size_t grow = (arenaUsed + need - arenaCommitted + ((size_t)4 << 20) - 1) & ~(((size_t)4 << 20) - 1);
        if (arenaCommitted + grow > ArenaReserve || !VirtualAlloc(arena + arenaCommitted, grow, MEM_COMMIT, PAGE_READWRITE))
        {
            arenaFail = 1;
            return NULL;
        }
        arenaCommitted += grow;
    }
    void *r = arena + arenaUsed;
    arenaUsed += need;
    if (ptr) memcpy(r, ptr, (size_t)size);   // a grow: the old block lies before the new one, inside the arena
    return r;
}

// ---- roots and targets ----
#define MAXT 8192
static void *targets[MAXT];
static int targetRoot[MAXT];
static int nTargets, nFound;
static void **roots;
static int nRoots, nGiven, curRoot;
static void *filterClass;
static long long reported;

// the root list: one reservation of 64 M entries, committed 1 MB at a time (no heap)
static size_t rootsCommitted;
static const size_t RootsReserve = (size_t)64 << 20;

static void PushRoot(void *o)
{
    if (!roots)
    {
        roots = (void **)VirtualAlloc(NULL, RootsReserve * sizeof(void *), MEM_RESERVE, PAGE_NOACCESS);
        if (!roots) return;
        rootsCommitted = 0;
    }
    if ((size_t)(nRoots + 1) * sizeof(void *) > rootsCommitted)
    {
        if (rootsCommitted + ((size_t)1 << 20) > RootsReserve * sizeof(void *)) return;
        if (!VirtualAlloc((char *)roots + rootsCommitted, (size_t)1 << 20, MEM_COMMIT, PAGE_READWRITE)) return;
        rootsCommitted += (size_t)1 << 20;
    }
    roots[nRoots++] = o;
}

static void CbRegister(void **arr, int size, void *ud)
{
    (void)ud;
    for (int i = 0; i < size; i++)
    {
        void *o = arr[i];
        reported++;
        for (int t = 0; t < nTargets; t++)
            if (targets[t] == o)
            {
                if (targetRoot[t] == -1) { targetRoot[t] = curRoot; nFound++; }
                break;
            }
    }
}

// objects the walk must not pass through (the path found so far): marked the way the walk marks what it has seen, before it
// starts, and unmarked after it (the walk's own finalize only clears what it marked itself)
#define MAXB 4096
static void *blocked[MAXB];
static unsigned char blockMarked[MAXB];
static int nBlocked;

static void MarkBlocked(void)
{
    for (int b = 0; b < nBlocked; b++)
    {
        uintptr_t *vt = (uintptr_t *)blocked[b];   // MonoObject: the vtable pointer first, its low bit is the walk's mark
        blockMarked[b] = (unsigned char)!(*vt & 1);
        *vt |= 1;
    }
}

static void UnmarkBlocked(void)
{
    for (int b = 0; b < nBlocked; b++)
        if (blockMarked[b]) { *(uintptr_t *)blocked[b] &= ~(uintptr_t)1; blockMarked[b] = 0; }
}

static void CbHandle(void *data, void *user)
{
    (void)user;
    if (data) PushRoot(data);
}

// ---- every other thread of the process, suspended for the walk ----
#define MAXS 4096
static HANDLE suspended[MAXS];
static int nSusp;

// what the scan needs of each suspended thread: its stack in use and its integer registers
typedef struct
{
    DWORD tid;
    int ok;
    uintptr_t rsp, base, limit;
    uintptr_t regs[16];
} ThreadRec;
static ThreadRec threadRec[MAXS];
static int nThreadRec;
typedef long (*ntqit_t)(HANDLE h, int cls, void *info, DWORD len, DWORD *ret);
static ntqit_t p_ntqit;
typedef struct
{
    long ExitStatus;
    void *TebBaseAddress;
    void *UniqueProcess, *UniqueThread;
    uintptr_t AffinityMask;
    long Priority, BasePriority;
} THREAD_BASIC_INFORMATION;

static void SuspendOthersEx(int record)
{
    DWORD pid = GetCurrentProcessId(), me = GetCurrentThreadId();
    nSusp = 0;
    nThreadRec = 0;
    HANDLE snap = CreateToolhelp32Snapshot(TH32CS_SNAPTHREAD, 0);
    if (snap == INVALID_HANDLE_VALUE) return;
    THREADENTRY32 te;
    te.dwSize = sizeof(te);
    if (Thread32First(snap, &te))
        do
        {
            if (te.th32OwnerProcessID != pid || te.th32ThreadID == me) continue;
            HANDLE h = OpenThread(THREAD_SUSPEND_RESUME | THREAD_GET_CONTEXT | (record ? THREAD_QUERY_INFORMATION : 0), FALSE, te.th32ThreadID);
            if (!h) continue;
            if (SuspendThread(h) == (DWORD)-1) { CloseHandle(h); continue; }
            __declspec(align(16)) unsigned char ctx[1232];   // CONTEXT (x64): ContextFlags at 0x30
            *(DWORD *)(ctx + 0x30) = record ? 0x00100003 : 0x00100002;   // CONTEXT_CONTROL | CONTEXT_INTEGER, or INTEGER
            BOOL got = GetThreadContext(h, ctx);   // returns once the thread has really stopped
            if (nSusp < MAXS) suspended[nSusp++] = h;
            else { ResumeThread(h); CloseHandle(h); continue; }
            if (record && nThreadRec < MAXS)
            {
                ThreadRec *r = &threadRec[nThreadRec++];
                r->tid = te.th32ThreadID;
                r->ok = 0;
                if (!got) continue;
                for (int i = 0; i < 16; i++) r->regs[i] = *(uintptr_t *)(ctx + 0x78 + 8 * i);   // Rax .. R15
                r->rsp = *(uintptr_t *)(ctx + 0x98);
                THREAD_BASIC_INFORMATION tbi;
                if (p_ntqit && p_ntqit(h, 0, &tbi, sizeof(tbi), NULL) == 0 && tbi.TebBaseAddress)
                {
                    r->base = *(uintptr_t *)((char *)tbi.TebBaseAddress + 8);    // NT_TIB.StackBase
                    r->limit = *(uintptr_t *)((char *)tbi.TebBaseAddress + 16);  // NT_TIB.StackLimit
                    r->ok = r->rsp >= r->limit && r->rsp < r->base;
                }
            }
        } while (Thread32Next(snap, &te));
    CloseHandle(snap);
}

static void SuspendOthers(void) { SuspendOthersEx(0); }

static void ResumeOthers(void)
{
    for (int i = 0; i < nSusp; i++) { ResumeThread(suspended[i]); CloseHandle(suspended[i]); }
    nSusp = 0;
}

// ---- internal calls (class PerfFixesNativeProbe in the mod) ----
static void IcReset(void)
{
    nRoots = nGiven = nTargets = nFound = nBlocked = 0;
    reported = 0;
}

static int32_t IcBlock(void *o)
{
    if (!o || nBlocked >= MAXB) return -1;
    blocked[nBlocked] = o;
    blockMarked[nBlocked] = 0;
    return nBlocked++;
}

static void IcSetFilter(void *reflType)
{
    filterClass = reflType ? p_class_from_type(p_refl_type_get_type(reflType)) : NULL;
}

static int32_t IcAddRoot(void *o)
{
    if (!o) return -1;
    PushRoot(o);
    nGiven = nRoots;
    return nRoots - 1;
}

static int32_t IcAddTarget(void *o)
{
    if (!o || nTargets >= MAXT) return -1;
    targets[nTargets] = o;
    targetRoot[nTargets] = -1;
    return nTargets++;
}

// walks from every root in order (the mod's roots; then, flag 2, every static field Mono knows, noted as root -2; then,
// flag 1, every strong GC handle's target) and notes, for each target, the first root it was reached from. The garbage
// collector stays off until IcFinish.
static int32_t IcRun(int32_t flags)
{
    p_gc_off();
    nRoots = nGiven;
    if (flags & 1) p_handles(CbHandle, NULL);
    nFound = 0;
    for (int t = 0; t < nTargets; t++) targetRoot[t] = -1;
    arena = (char *)VirtualAlloc(NULL, ArenaReserve, MEM_RESERVE, PAGE_NOACCESS);
    if (!arena) return -2;
    arenaUsed = arenaCommitted = 0;
    arenaFail = 0;
    void *st = p_alloc(filterClass, 0, CbRegister, NULL, CbRealloc);
    if (!st) { VirtualFree(arena, 0, MEM_RELEASE); arena = NULL; return -3; }
    SuspendOthers();
    MarkBlocked();
    for (int i = 0; i < nGiven && nFound < nTargets && !arenaFail; i++)
    {
        curRoot = i;
        p_root(roots[i], st);
    }
    if ((flags & 2) && nFound < nTargets && !arenaFail)
    {
        curRoot = -2;
        p_statics(st);
    }
    for (int i = nGiven; i < nRoots && nFound < nTargets && !arenaFail; i++)
    {
        curRoot = i;
        p_root(roots[i], st);
    }
    p_finalize(st);   // clears every mark before anything else runs
    UnmarkBlocked();
    ResumeOthers();
    p_free(st);
    VirtualFree(arena, 0, MEM_RELEASE);
    arena = NULL;
    return arenaFail ? -4 : nFound;
}

static int32_t IcTargetRoot(int32_t t) { return t >= 0 && t < nTargets ? targetRoot[t] : -1; }
static int32_t IcGivenCount(void) { return nGiven; }
static int32_t IcRootCount(void) { return nRoots; }
static void *IcRootAt(int32_t i) { return i >= 0 && i < nRoots ? roots[i] : NULL; }   // only while the collector is off
static int64_t IcReported(void) { return reported; }
static void IcFinish(void) { p_gc_on(); }

// ==== scan: what still holds removed entities that no root reaches ("perffix deadrefs native", after the walk) ====
// The walk from the roots (every static field, every strong GC handle) marks everything they reach; a second walk from
// the given entities then marks only what they reach and no root does: the dead graph. With the marks still in the object
// headers it reads every word the collector may scan without knowing its type: each thread's stack and registers, every
// module's writable data, and the whole managed heap. A heap word pointing into the set from outside it lies in an object
// the walk reached (a reference the walk does not follow: a conservatively scanned field), in an object it did not reach
// (garbage, or held the same way: that object joins the set and is looked up at the next level), or in memory with no
// object header (Mono's own memory: thread statics, internal tables). Stacks, registers and module data are matched
// against the whole set at the end.

typedef struct { void *start; SIZE_T size; } HeapSect;
typedef void (*HeapSectProc)(HeapSect *s, void *ud);
typedef void (*heap_foreach_t)(HeapSectProc cb, void *ud);
typedef unsigned (*get_size_t)(void *o);
typedef const char *(*class_name_t)(void *klass);
typedef void *(*domain_get_t)(void);
typedef void *(*string_new_t)(void *domain, const char *text);
typedef int (*int_t)(void);
typedef char *(*type_name_t)(void *type);
typedef void (*free_t)(void *p);
static heap_foreach_t p_heap_foreach;
static get_size_t p_get_size;
static class_name_t p_class_name, p_class_ns;
static ptr_ptr_t p_class_get_type;
static type_name_t p_type_get_name;
static free_t p_mono_free;
static domain_get_t p_domain_get;
static string_new_t p_string_new;
static int_t p_pending_fin;
extern char __ImageBase;

// scratch memory: one reservation, committed as needed, never reused (fresh pages are zero), released at the end
static char *scr;
static size_t scrUsed, scrCommitted;
static const size_t ScrReserve = (size_t)8 << 30;
static int scrFail;
static void *ScrAlloc(size_t n)
{
    n = (n + 15) & ~(size_t)15;
    if (!scr)
    {
        scr = (char *)VirtualAlloc(NULL, ScrReserve, MEM_RESERVE, PAGE_NOACCESS);
        scrUsed = scrCommitted = 0;
        if (!scr) { scrFail = 1; return NULL; }
    }
    if (scrUsed + n > scrCommitted)
    {
        size_t grow = (scrUsed + n - scrCommitted + ((size_t)16 << 20) - 1) & ~(((size_t)16 << 20) - 1);
        if (scrCommitted + grow > ScrReserve || !VirtualAlloc(scr + scrCommitted, grow, MEM_COMMIT, PAGE_READWRITE)) { scrFail = 1; return NULL; }
        scrCommitted += grow;
    }
    void *r = scr + scrUsed;
    scrUsed += n;
    return r;
}
static void ScrRelease(void)
{
    if (scr) VirtualFree(scr, 0, MEM_RELEASE);
    scr = NULL;
    scrUsed = scrCommitted = 0;
}

// open-addressing pointer set (0 = empty)
static uintptr_t Mix(uintptr_t v)
{
    v ^= v >> 29;
    v *= 0xBF58476D1CE4E5B9ull;
    v ^= v >> 32;
    return v;
}
typedef struct { uintptr_t *t; size_t mask, n, max; } PtrSet;
static int SetInit(PtrSet *s, int bits)
{
    size_t cap = (size_t)1 << bits;
    s->t = (uintptr_t *)ScrAlloc(cap * sizeof(uintptr_t));
    s->mask = cap - 1;
    s->n = 0;
    s->max = cap / 4 * 3;
    return s->t != NULL;
}
static int SetAdd(PtrSet *s, uintptr_t v)   // 1 added, 0 there already, -1 full
{
    if (!s->t || !v) return -1;
    size_t i = Mix(v) & s->mask;
    for (;;)
    {
        uintptr_t c = s->t[i];
        if (c == v) return 0;
        if (!c)
        {
            if (s->n >= s->max) return -1;
            s->t[i] = v;
            s->n++;
            return 1;
        }
        i = (i + 1) & s->mask;
    }
}
static int SetHas(const PtrSet *s, uintptr_t v)
{
    if (!s->t || !v) return 0;
    size_t i = Mix(v) & s->mask;
    for (;;)
    {
        uintptr_t c = s->t[i];
        if (c == v) return 1;
        if (!c) return 0;
        i = (i + 1) & s->mask;
    }
}

// ---- what the walks report ----
static PtrSet vtSet;   // vtables of every object either walk reached: a heap word equal to one starts an object
static uintptr_t *dObj;
static int nD, capD, dOver, scanPhase;

static void CbCollect(void **arr, int size, void *ud)
{
    (void)ud;
    for (int i = 0; i < size; i++)
    {
        uintptr_t o = (uintptr_t)arr[i];
        if (!o) continue;
        reported++;
        SetAdd(&vtSet, *(uintptr_t *)o & ~(uintptr_t)1);
        if (scanPhase == 1)
        {
            if (nD < capD) dObj[nD++] = o;
            else dOver = 1;
        }
    }
}

static void *KlassOf(uintptr_t o) { return *(void **)(*(uintptr_t *)o & ~(uintptr_t)1); }   // MonoVTable.klass

// an object's size; a marked header (low bit) is unmarked for the call
static uintptr_t ObjSize(uintptr_t o)
{
    uintptr_t *h = (uintptr_t *)o;
    uintptr_t vt = *h;
    if (vt & 1) *h = vt & ~(uintptr_t)1;
    uintptr_t n = p_get_size((void *)o);
    *h = vt;
    return n;
}

// ---- the set: sorted intervals [s, e), with the level each joined at, and a page filter ----
typedef struct { uintptr_t s, e; int lvl, pad; } Iv;
static Iv *iv;
static int nIv, capIv, nSorted;
static uintptr_t ivMin, ivMax;   // of the sorted part
static unsigned char *pageBits;  // a bit per 4 KB page from pbBase: does an interval of the sorted part touch it
static uintptr_t pbBase, pbCount;

static int IvAdd(uintptr_t s, uintptr_t e, int lvl)
{
    if (nIv >= capIv || e <= s) return 0;
    iv[nIv].s = s;
    iv[nIv].e = e;
    iv[nIv].lvl = lvl;
    nIv++;
    return 1;
}
static void IvSift(int i, int n)
{
    for (;;)
    {
        int c = 2 * i + 1;
        if (c >= n) return;
        if (c + 1 < n && iv[c + 1].s > iv[c].s) c++;
        if (iv[c].s <= iv[i].s) return;
        Iv t = iv[i];
        iv[i] = iv[c];
        iv[c] = t;
        i = c;
    }
}
static void IvSort(void)
{
    for (int i = nIv / 2 - 1; i >= 0; i--) IvSift(i, nIv);
    for (int n = nIv - 1; n > 0; n--)
    {
        Iv t = iv[0];
        iv[0] = iv[n];
        iv[n] = t;
        IvSift(0, n);
    }
    if (nIv > 1)
    {
        int w = 1;
        for (int r = 1; r < nIv; r++)
        {
            if (iv[r].s == iv[w - 1].s) { if (iv[r].lvl < iv[w - 1].lvl) iv[w - 1].lvl = iv[r].lvl; continue; }
            iv[w++] = iv[r];
        }
        nIv = w;
    }
    nSorted = nIv;
    // the page filter, for the sorted part (most heap words point elsewhere: one bit read, mostly from cache)
    pageBits = NULL;
    pbBase = pbCount = 0;
    ivMin = ~(uintptr_t)0;
    ivMax = 0;
    if (nSorted == 0) return;
    ivMin = iv[0].s;
    for (int i = 0; i < nSorted; i++) if (iv[i].e > ivMax) ivMax = iv[i].e;
    uintptr_t lo = ivMin >> 12, n = ((ivMax - 1) >> 12) - lo + 1;
    if (n > ((uintptr_t)1 << 28)) return;   // spread too wide: the binary search alone
    pageBits = (unsigned char *)ScrAlloc((size_t)((n + 7) >> 3));
    if (!pageBits) return;
    pbBase = lo;
    pbCount = n;
    for (int i = 0; i < nSorted; i++)
        for (uintptr_t pg = (iv[i].s >> 12) - lo; pg <= ((iv[i].e - 1) >> 12) - lo; pg++) pageBits[pg >> 3] |= (unsigned char)(1u << (pg & 7));
}
static int IvFind(uintptr_t w)   // the sorted interval holding w, or -1
{
    if (w < ivMin || w >= ivMax) return -1;
    if (pageBits)
    {
        uintptr_t pg = (w >> 12) - pbBase;
        if (pg >= pbCount || !(pageBits[pg >> 3] & (1u << (pg & 7)))) return -1;
    }
    int lo = 0, hi = nSorted - 1, best = -1;
    while (lo <= hi)
    {
        int mid = (lo + hi) >> 1;
        if (iv[mid].s <= w) { best = mid; lo = mid + 1; }
        else hi = mid - 1;
    }
    return best >= 0 && w < iv[best].e ? best : -1;
}

// ---- readable memory ----
static int Readable(DWORD prot)
{
    if (prot & 0x101) return 0;   // PAGE_NOACCESS, PAGE_GUARD
    prot &= 0xFF;
    return prot == 0x02 || prot == 0x04 || prot == 0x08 || prot == 0x20 || prot == 0x40 || prot == 0x80;
}
typedef void (*RangeFn)(uintptr_t s, uintptr_t e, void *ud);
static void ForReadable(uintptr_t s, uintptr_t e, RangeFn f, void *ud)
{
    while (s < e)
    {
        MEMORY_BASIC_INFORMATION mbi;
        if (!VirtualQuery((void *)s, &mbi, sizeof(mbi))) return;
        uintptr_t re = (uintptr_t)mbi.BaseAddress + mbi.RegionSize;
        if (re <= s) return;
        uintptr_t ce = re < e ? re : e;
        if (mbi.State == MEM_COMMIT && Readable(mbi.Protect)) f(s, ce, ud);
        s = ce;
    }
}

// ---- counts by type ----
#define MAXTN 48
typedef struct { void *k; int64_t n; } TypeN;
typedef struct { TypeN t[MAXTN]; int n; int64_t other; } TypeTab;
static void TypeCount(TypeTab *tt, void *k)
{
    for (int i = 0; i < tt->n; i++)
        if (tt->t[i].k == k) { tt->t[i].n++; return; }
    if (tt->n < MAXTN) { tt->t[tt->n].k = k; tt->t[tt->n].n = 1; tt->n++; }
    else tt->other++;
}

#define MAXLVL 12
#define MAXEX 12
typedef struct { void *ck; uint32_t off; void *tk; int64_t n; } Ex;
typedef struct
{
    int64_t live, unreached, raw, added;
    int wide, nLiveEx, nRawEx, liveExOver;
    TypeTab liveT, unreT, rawT;
    Ex liveEx[MAXEX];   // distinct (holder class, offset) pairs, counted
    uintptr_t rawEx[4];
    void *rawExT[4];
} LevelStat;
static LevelStat lv[MAXLVL];
static TypeTab dTypes;
static int curLvl;
static PtrSet lvlNew;
static const int64_t LvlCapAdd = 200000;

// the object holding p: the nearest object start at or before p (16-byte granules) that covers p; 0 if none
static uintptr_t FindObj(uintptr_t p, uintptr_t s, uintptr_t e)
{
    uintptr_t lo = p - s > ((uintptr_t)1 << 20) ? p - ((uintptr_t)1 << 20) : s;
    for (uintptr_t q = p & ~(uintptr_t)15; q >= lo; q -= 16)
    {
        uintptr_t v = *(uintptr_t *)q & ~(uintptr_t)1;
        if (v && SetHas(&vtSet, v))
        {
            uintptr_t sz = ObjSize(q);
            return sz && q + sz > p && q + sz <= e ? q : 0;
        }
        if (q < lo + 16) break;
    }
    return 0;
}

// ---- weak tables (ConditionalWeakTable): their Ephemeron[] arrays ----
// The collector marks a value only once its key is marked (mono_push_ephemerons), and Unity's liveness walk does not look
// into these arrays at all. So a value whose key lives holds what it references, and no walk from the roots shows it.
#define MAXE 64
typedef struct
{
    uintptr_t arr, owner, holder, holderRaw;
    void *keyTk, *valTk, *liveKeyK, *otherKeyK, *ownerK, *holderK;
    uint32_t ownerOff, holderOff;
    int64_t keyHits, valHits, valLiveKey, valDeadKey, valOtherKey, len, nOwners, nHolders;
    int lvl, ownerLive, holderLive;
} EphRec;
static EphRec eph[MAXE];
static int nEph, ephOver;
static void *ephK;   // the Ephemeron[] class, once seen
static int StrEq(const char *a, const char *b)
{
    if (!a || !b) return 0;
    while (*a && *a == *b) a++, b++;
    return *a == *b;
}
static int IsEphArr(void *k)
{
    if (ephK) return k == ephK;   // a non-generic struct: one array class
    if (StrEq(p_class_name(k), "Ephemeron[]") && StrEq(p_class_ns(k), "System.Runtime.CompilerServices")) { ephK = k; return 1; }
    return 0;
}
static void EphHit(uintptr_t c, uintptr_t p, void *tk)
{
    EphRec *r = NULL;
    for (int i = 0; i < nEph; i++) if (eph[i].arr == c) { r = &eph[i]; break; }
    if (!r)
    {
        if (nEph >= MAXE) { ephOver = 1; return; }
        r = &eph[nEph++];
        memset(r, 0, sizeof(*r));
        r->arr = c;
        r->lvl = curLvl + 1;
        r->len = (int64_t)*(uintptr_t *)(c + 0x18);   // MonoArray.max_length; the elements start at 0x20
    }
    uintptr_t rel = p - c;
    if (rel < 0x20) return;
    uintptr_t slot = c + 0x20 + ((rel - 0x20) & ~(uintptr_t)15);
    if (((rel - 0x20) & 8) == 0) { r->keyHits++; if (!r->keyTk) r->keyTk = tk; return; }
    r->valHits++;
    if (!r->valTk) r->valTk = tk;
    uintptr_t key = *(uintptr_t *)slot;
    if (!key) { r->valOtherKey++; return; }
    if (IvFind(key) >= 0) { r->valDeadKey++; return; }   // the key is held like the entities themselves
    if (*(uintptr_t *)key & 1) { r->valLiveKey++; if (!r->liveKeyK) r->liveKeyK = KlassOf(key); return; }
    r->valOtherKey++;
    if (!r->otherKeyK) r->otherKeyK = KlassOf(key);
}

// one pass over the heap for words equal to given addresses: the arrays' tables, then the tables' holders
static PtrSet want;
static unsigned char wantBits[8192];   // a 64K-bit filter on (address >> 4) before the set
static int passKind;
static void WantClear(void) { memset(wantBits, 0, sizeof(wantBits)); }
static void WantAdd(uintptr_t a)
{
    if (!a) return;
    SetAdd(&want, a);
    uintptr_t b = (a >> 4) & 0xFFFF;
    wantBits[b >> 3] |= (unsigned char)(1u << (b & 7));
}
static void RefRange(uintptr_t s, uintptr_t e, void *ud)
{
    (void)ud;
    for (uintptr_t p = (s + 7) & ~(uintptr_t)7; p + 8 <= e; p += 8)
    {
        uintptr_t w = *(uintptr_t *)p;
        if (!w || (w & 15)) continue;
        uintptr_t b = (w >> 4) & 0xFFFF;
        if (!(wantBits[b >> 3] & (1u << (b & 7))) || !SetHas(&want, w)) continue;
        uintptr_t c = FindObj(p, s, e);
        for (int i = 0; i < nEph; i++)
        {
            EphRec *r = &eph[i];
            if (passKind == 1 && r->arr == w)
            {
                if (!c) continue;
                r->nOwners++;
                if (r->owner) continue;
                r->owner = c;
                r->ownerK = KlassOf(c);
                r->ownerOff = (uint32_t)(p - c);
                r->ownerLive = (int)(*(uintptr_t *)c & 1);
            }
            else if (passKind == 2 && r->owner && r->owner == w)
            {
                r->nHolders++;
                if (!c) { if (!r->holderRaw) r->holderRaw = p; continue; }
                if (r->holder) continue;
                r->holder = c;
                r->holderK = KlassOf(c);
                r->holderOff = (uint32_t)(p - c);
                r->holderLive = (int)(*(uintptr_t *)c & 1);
            }
        }
    }
}
static void CbRefSect(HeapSect *hs, void *ud)
{
    (void)ud;
    uintptr_t s = (uintptr_t)hs->start;
    ForReadable(s, s + hs->size, RefRange, NULL);
}

static void ScanHeapRange(uintptr_t s, uintptr_t e, void *ud)
{
    (void)ud;
    LevelStat *L = &lv[curLvl + 1];
    for (uintptr_t p = (s + 7) & ~(uintptr_t)7; p + 8 <= e; p += 8)
    {
        uintptr_t w = *(uintptr_t *)p;
        int k = IvFind(w);
        if (k < 0 || iv[k].lvl != curLvl) continue;
        if (IvFind(p) >= 0) continue;   // a reference inside the set itself
        void *tk = KlassOf(iv[k].s);
        uintptr_t c = FindObj(p, s, e);
        if (!c)
        {
            L->raw++;
            TypeCount(&L->rawT, tk);
            if (L->nRawEx < 4) { L->rawEx[L->nRawEx] = p; L->rawExT[L->nRawEx] = tk; L->nRawEx++; }
            continue;
        }
        void *ck = KlassOf(c);
        if (*(uintptr_t *)c & 1)
        {
            L->live++;
            TypeCount(&L->liveT, ck);
            uint32_t off = (uint32_t)(p - c);
            if (IsEphArr(ck)) { EphHit(c, p, tk); off = 0xFFFFFFFF; }   // one entry for all slots of an array
            int x = 0;
            for (; x < L->nLiveEx; x++) if (L->liveEx[x].ck == ck && L->liveEx[x].off == off) break;
            if (x < L->nLiveEx) L->liveEx[x].n++;
            else if (L->nLiveEx < MAXEX) { Ex *ex = &L->liveEx[L->nLiveEx++]; ex->ck = ck; ex->off = off; ex->tk = tk; ex->n = 1; }
            else L->liveExOver = 1;
            continue;
        }
        L->unreached++;
        TypeCount(&L->unreT, ck);
        if (SetAdd(&lvlNew, c) == 1)
        {
            if (L->added < LvlCapAdd && IvAdd(c, c + ObjSize(c), curLvl + 1)) L->added++;
            else L->wide = 1;
        }
    }
}
static void CbHeapSect(HeapSect *hs, void *ud)
{
    (void)ud;
    uintptr_t s = (uintptr_t)hs->start;
    ForReadable(s, s + hs->size, ScanHeapRange, NULL);
}

// ---- stacks, registers, module data ----
typedef struct { DWORD tid; int reg, lvl, exact; uintptr_t depth, fromTop; void *tk; } StackHit;
static StackHit sHit[40];
static int nSHit;
static int64_t sHits, thrHits[MAXS + 1];
typedef struct { int ti; DWORD tid; uintptr_t base, rsp; } StackCtx;
static void StackWord(StackCtx *c, int reg, uintptr_t w, uintptr_t at)
{
    int k = IvFind(w);
    if (k < 0) return;
    sHits++;
    thrHits[c->ti]++;
    if (nSHit < 40)
    {
        StackHit *h = &sHit[nSHit++];
        h->tid = c->tid;
        h->reg = reg;
        h->lvl = iv[k].lvl;
        h->exact = w == iv[k].s;
        h->depth = reg ? 0 : c->base - at;
        h->fromTop = reg ? 0 : at - c->rsp;
        h->tk = KlassOf(iv[k].s);
    }
}
static void StackRangeScan(uintptr_t s, uintptr_t e, void *ud)
{
    for (uintptr_t p = (s + 7) & ~(uintptr_t)7; p + 8 <= e; p += 8) StackWord((StackCtx *)ud, 0, *(uintptr_t *)p, p);
}

#define MAXM 1024
#define MAXMR 8192
static uintptr_t modBase[MAXM];
static unsigned short modName[MAXM][40];
static int64_t modHits[MAXM];
static int nMod;
typedef struct { uintptr_t s, e; int mi; } ModRange;
static ModRange modRange[MAXMR];
static int nModRange;
typedef struct { int mi, lvl, exact; uintptr_t off; void *tk; } ModHit;
static ModHit mHit[24];
static int nMHit;
static int64_t mHits;

static void AddModuleRanges(uintptr_t base, DWORD size, int mi)
{
    if (size < 0x1000 || *(unsigned short *)base != 0x5A4D) return;
    uint32_t lfanew = *(uint32_t *)(base + 0x3C);
    if (lfanew > 0x800) return;
    uintptr_t nt = base + lfanew;
    if (*(uint32_t *)nt != 0x4550) return;
    unsigned nsec = *(unsigned short *)(nt + 6), optSize = *(unsigned short *)(nt + 20);
    uintptr_t sec = nt + 24 + optSize;
    for (unsigned i = 0; i < nsec && i < 96; i++, sec += 40)
    {
        uint32_t vsize = *(uint32_t *)(sec + 8), va = *(uint32_t *)(sec + 12), ch = *(uint32_t *)(sec + 36);
        if (!(ch & 0x80000000u) || !vsize || va + vsize > size + 0x100000u || nModRange >= MAXMR) continue;
        modRange[nModRange].s = base + va;
        modRange[nModRange].e = base + va + vsize;
        modRange[nModRange].mi = mi;
        nModRange++;
    }
}
static void EnumModules(void)
{
    nMod = nModRange = 0;
    HANDLE snap = CreateToolhelp32Snapshot(TH32CS_SNAPMODULE, 0);
    if (snap == INVALID_HANDLE_VALUE) return;
    MODULEENTRY32W me;
    me.dwSize = sizeof(me);
    if (Module32FirstW(snap, &me))
        do
        {
            if (nMod >= MAXM) break;
            if ((uintptr_t)me.modBaseAddr == (uintptr_t)&__ImageBase) continue;   // this probe's own tables
            int mi = nMod++;
            modBase[mi] = (uintptr_t)me.modBaseAddr;
            modHits[mi] = 0;
            int i = 0;
            for (; i < 39 && me.szModule[i]; i++) modName[mi][i] = me.szModule[i];
            modName[mi][i] = 0;
            AddModuleRanges((uintptr_t)me.modBaseAddr, me.modBaseSize, mi);
        } while (Module32NextW(snap, &me));
    CloseHandle(snap);
}
static void ModRangeScan(uintptr_t s, uintptr_t e, void *ud)
{
    int mi = *(int *)ud;
    for (uintptr_t p = (s + 7) & ~(uintptr_t)7; p + 8 <= e; p += 8)
    {
        uintptr_t w = *(uintptr_t *)p;
        int k = IvFind(w);
        if (k < 0) continue;
        mHits++;
        modHits[mi]++;
        if (nMHit < 24)
        {
            ModHit *h = &mHit[nMHit++];
            h->mi = mi;
            h->lvl = iv[k].lvl;
            h->exact = w == iv[k].s;
            h->off = p - modBase[mi];
            h->tk = KlassOf(iv[k].s);
        }
    }
}

// ---- the report ----
static char rep[65536];
static int repLen;
static void Put(const char *s)
{
    while (*s && repLen < (int)sizeof(rep) - 1) rep[repLen++] = *s++;
    rep[repLen] = 0;
}
static void PutC(char c)
{
    if (repLen < (int)sizeof(rep) - 1) rep[repLen++] = c;
    rep[repLen] = 0;
}
static void PutU(uint64_t v)
{
    char b[24];
    int n = 0;
    do { b[n++] = (char)('0' + v % 10); v /= 10; } while (v);
    while (n) PutC(b[--n]);
}
static void PutX(uint64_t v)
{
    char b[20];
    int n = 0;
    Put("0x");
    do { int d = (int)(v & 15); b[n++] = (char)(d < 10 ? '0' + d : 'a' + d - 10); v >>= 4; } while (v);
    while (n) PutC(b[--n]);
}
static void PutKlass(void *k)
{
    if (!k) { Put("?"); return; }
    const char *ns = p_class_ns(k), *nm = p_class_name(k);
    if (ns && *ns) { Put(ns); PutC('.'); }
    Put(nm ? nm : "?");
}
// the full name with generic arguments (mono_type_get_name), else the short one; only after the threads run again
static void PutFull(void *k)
{
    if (!k) { Put("?"); return; }
    if (p_class_get_type && p_type_get_name)
    {
        char *n = p_type_get_name(p_class_get_type(k));
        if (n)
        {
            Put(n);
            if (p_mono_free) p_mono_free(n);
            return;
        }
    }
    PutKlass(k);
}
static void PutTypes(TypeTab *tt, int top)
{
    for (int shown = 0; shown < top; shown++)   // largest first, picked one by one
    {
        int best = -1;
        for (int i = 0; i < tt->n; i++)
            if (tt->t[i].n > 0 && (best < 0 || tt->t[i].n > tt->t[best].n)) best = i;
        if (best < 0) return;
        if (shown) Put(", ");
        PutKlass(tt->t[best].k);
        PutC(' ');
        PutU((uint64_t)tt->t[best].n);
        tt->t[best].n = -tt->t[best].n;   // shown (the counts are not needed again)
    }
    for (int i = 0; i < tt->n; i++) if (tt->t[i].n > 0) { Put(", ..."); return; }
    if (tt->other) Put(", ...");
}

static void *IcScan(int32_t levels)
{
    repLen = 0;
    rep[0] = 0;
    if (!p_heap_foreach || !p_get_size || !p_class_name || !p_class_ns || !p_string_new || !p_domain_get)
    {
        Put("scan: this Mono lacks a function the scan needs");
        return p_string_new ? p_string_new(p_domain_get(), rep) : NULL;
    }
    if (nTargets == 0) { Put("scan: no entities given"); return p_string_new(p_domain_get(), rep); }
    if (levels < 1) levels = 1;
    if (levels > MAXLVL - 2) levels = MAXLVL - 2;
    scrFail = 0;
    nD = dOver = 0;
    nIv = nSorted = 0;
    nSHit = nMHit = 0;
    sHits = mHits = 0;
    reported = 0;
    ivMin = ~(uintptr_t)0;
    ivMax = 0;
    pageBits = NULL;
    memset(lv, 0, sizeof(lv));
    memset(&dTypes, 0, sizeof(dTypes));
    nEph = ephOver = 0;
    memset(thrHits, 0, sizeof(thrHits));
    int pend = p_pending_fin ? p_pending_fin() : -1;
    EnumModules();   // before anything is suspended: the module list takes the loader lock

    p_gc_off();
    nRoots = nGiven = 0;
    p_handles(CbHandle, NULL);
    int64_t handles = nRoots;
    capD = 4 << 20;
    dObj = (uintptr_t *)ScrAlloc((size_t)capD * sizeof(uintptr_t));
    if (!SetInit(&vtSet, 20) || !dObj)
    {
        ScrRelease();
        p_gc_on();
        Put("scan: out of memory");
        return p_string_new(p_domain_get(), rep);
    }
    arena = (char *)VirtualAlloc(NULL, ArenaReserve, MEM_RESERVE, PAGE_NOACCESS);
    arenaUsed = arenaCommitted = 0;
    arenaFail = 0;
    void *st = arena ? p_alloc(NULL, 0, CbCollect, NULL, CbRealloc) : NULL;
    if (!st)
    {
        if (arena) VirtualFree(arena, 0, MEM_RELEASE);
        arena = NULL;
        ScrRelease();
        p_gc_on();
        Put("scan: the walk could not start");
        return p_string_new(p_domain_get(), rep);
    }

    SuspendOthersEx(1);
    volatile uintptr_t anchor = 0;
    uintptr_t myRsp = (uintptr_t)&anchor, myBase = __readgsqword(8);
    scanPhase = 0;
    p_statics(st);
    for (int i = 0; i < nRoots && !arenaFail; i++) p_root(roots[i], st);
    int64_t liveObjs = reported;
    scanPhase = 1;
    reported = 0;
    for (int t = 0; t < nTargets && !arenaFail; t++) p_root(targets[t], st);

    // the dead graph, as intervals
    capIv = nD + nTargets + (int)(levels * LvlCapAdd) + 16;
    iv = (Iv *)ScrAlloc((size_t)capIv * sizeof(Iv));
    uint64_t dBytes = 0;
    if (iv)
    {
        for (int t = 0; t < nTargets; t++)
        {
            uintptr_t o = (uintptr_t)targets[t], sz = ObjSize(o);
            if (sz && sz < ((uintptr_t)1 << 28)) IvAdd(o, o + sz, 0);
        }
        for (int i = 0; i < nD; i++)
        {
            uintptr_t o = dObj[i], sz = ObjSize(o);
            if (!sz || sz >= ((uintptr_t)1 << 28)) continue;
            IvAdd(o, o + sz, 0);
            dBytes += sz;
            TypeCount(&dTypes, KlassOf(o));
        }
        IvSort();
        int last = 0;
        for (curLvl = 0; curLvl < levels; curLvl++)
        {
            last = curLvl + 1;
            if (!SetInit(&lvlNew, 19)) break;
            p_heap_foreach(CbHeapSect, NULL);
            IvSort();
            if (lv[curLvl + 1].added == 0) break;
        }
        curLvl = last;
        // the weak tables whose arrays point in: which table each array is, then what holds that table
        if (nEph && SetInit(&want, 10))
        {
            WantClear();
            for (int i = 0; i < nEph; i++) WantAdd(eph[i].arr);
            passKind = 1;
            p_heap_foreach(CbRefSect, NULL);
            if (SetInit(&want, 10))
            {
                WantClear();
                int any = 0;
                for (int i = 0; i < nEph; i++) if (eph[i].owner) { WantAdd(eph[i].owner); any = 1; }
                passKind = 2;
                if (any) p_heap_foreach(CbRefSect, NULL);
            }
        }
        // stacks and registers of every thread, then module data, against the whole set
        for (int i = 0; i < nThreadRec; i++)
        {
            ThreadRec *r = &threadRec[i];
            StackCtx c;
            c.ti = i;
            c.tid = r->tid;
            c.base = r->base;
            c.rsp = r->rsp;
            for (int g = 0; g < 16; g++) StackWord(&c, 1, r->regs[g], 0);
            if (r->ok) ForReadable(r->rsp, r->base, StackRangeScan, &c);
        }
        {
            StackCtx c;
            c.ti = MAXS;
            c.tid = GetCurrentThreadId();
            c.base = myBase;
            c.rsp = myRsp;
            ForReadable(myRsp, myBase, StackRangeScan, &c);
        }
        for (int i = 0; i < nModRange; i++)
        {
            int mi = modRange[i].mi;
            ForReadable(modRange[i].s, modRange[i].e, ModRangeScan, &mi);
        }
    }
    p_finalize(st);   // clears every mark before anything else runs
    ResumeOthers();
    p_free(st);
    VirtualFree(arena, 0, MEM_RELEASE);
    arena = NULL;

    // the report (after the threads run again: only reading what was gathered)
    Put("scan of ");
    PutU((uint64_t)nTargets);
    Put(" removed entities no root reaches: ");
    PutU((uint64_t)liveObjs);
    Put(" objects reached from ");
    PutU((uint64_t)handles);
    Put(" strong GC handles and the static fields; finalizers waiting: ");
    Put(pend < 0 ? "?" : pend ? "yes" : "no");
    Put("; dead graph ");
    PutU((uint64_t)nD);
    Put(" objects, ");
    PutU(dBytes >> 10);
    Put(" KB");
    if (dOver) Put(" (cut)");
    Put(" (");
    PutTypes(&dTypes, 8);
    Put(")");
    if (!iv || scrFail || arenaFail) Put("; out of memory, stopped");
    for (int l = 1; l <= curLvl && l < MAXLVL; l++)
    {
        LevelStat *L = &lv[l];
        Put(" || level ");
        PutU((uint64_t)l);
        Put(": words pointing in from outside: in objects the walk reached ");
        PutU((uint64_t)L->live);
        if (L->live)
        {
            Put(" (");
            PutTypes(&L->liveT, 6);
            Put("; by field:");
            for (int i = 0; i < L->nLiveEx; i++)
            {
                Put(i ? ", " : " ");
                PutFull(L->liveEx[i].ck);
                if (L->liveEx[i].off == 0xFFFFFFFF) Put(" (weak table slots)");
                else { Put("+"); PutX(L->liveEx[i].off); }
                Put(" -> ");
                PutKlass(L->liveEx[i].tk);
                PutC(' ');
                PutU((uint64_t)L->liveEx[i].n);
            }
            if (L->liveExOver) Put(", ...");
            Put(")");
        }
        Put(", in objects it did not reach ");
        PutU((uint64_t)L->unreached);
        if (L->unreached)
        {
            Put(" (");
            PutTypes(&L->unreT, 8);
            Put("; ");
            PutU((uint64_t)L->added);
            Put(" objects looked up next");
            if (L->wide) Put(", more not");
            Put(")");
        }
        Put(", in memory with no object header ");
        PutU((uint64_t)L->raw);
        if (L->raw)
        {
            Put(" (to ");
            PutTypes(&L->rawT, 6);
            Put("; at");
            for (int i = 0; i < L->nRawEx; i++)
            {
                PutC(' ');
                PutX(L->rawEx[i]);
            }
            Put(")");
        }
    }
    Put(" || weak tables (the walk does not look into them; a value is held while its key lives): ");
    PutU((uint64_t)nEph);
    Put(" arrays point in");
    if (ephOver) Put(" (more not listed)");
    for (int i = 0; i < nEph; i++)
    {
        EphRec *r = &eph[i];
        Put(i ? "; " : ": ");
        Put("[");
        PutU((uint64_t)i);
        Put("] level ");
        PutU((uint64_t)r->lvl);
        Put(", ");
        PutU((uint64_t)r->len);
        Put(" slots: keys ");
        PutU((uint64_t)r->keyHits);
        if (r->keyHits) { Put(" (-> "); PutKlass(r->keyTk); Put(")"); }
        Put(", values ");
        PutU((uint64_t)r->valHits);
        if (r->valHits)
        {
            Put(" (-> ");
            PutKlass(r->valTk);
            Put("; key reached by the walk ");
            PutU((uint64_t)r->valLiveKey);
            if (r->valLiveKey) { Put(" e.g. "); PutFull(r->liveKeyK); }
            Put(", key held like the entities ");
            PutU((uint64_t)r->valDeadKey);
            Put(", key not reached ");
            PutU((uint64_t)r->valOtherKey);
            if (r->otherKeyK) { Put(" e.g. "); PutFull(r->otherKeyK); }
            Put(")");
        }
        Put("; table ");
        if (!r->owner) Put("not found");
        else
        {
            PutFull(r->ownerK);
            Put(" at ");
            PutX(r->owner);
            Put(r->ownerLive ? " (reached)" : " (not reached)");
            if (r->nOwners > 1) { Put(", "); PutU((uint64_t)r->nOwners); Put(" refs to the array"); }
            Put(", held by ");
            if (r->holder)
            {
                PutFull(r->holderK);
                Put("+");
                PutX(r->holderOff);
                Put(r->holderLive ? " (reached)" : " (not reached)");
            }
            if (r->holderRaw) { Put(r->holder ? " and " : ""); Put("memory with no object header at "); PutX(r->holderRaw); }
            if (!r->holder && !r->holderRaw) Put("nothing in the heap (a static field outside it?)");
            if (r->nHolders > 1) { Put(", "); PutU((uint64_t)r->nHolders); Put(" refs to the table"); }
        }
    }
    Put(" || stacks and registers: ");
    PutU((uint64_t)sHits);
    Put(" words");
    if (sHits)
    {
        Put(" (threads:");
        int shown = 0;
        for (int i = 0; i <= MAXS && shown < 12; i++)
        {
            if (!thrHits[i]) continue;
            if (i < MAXS && i >= nThreadRec) continue;
            PutC(' ');
            PutU(i == MAXS ? GetCurrentThreadId() : threadRec[i].tid);
            if (i == MAXS) Put("[this one]");
            PutC('=');
            PutU((uint64_t)thrHits[i]);
            shown++;
        }
        Put("; e.g.");
        for (int i = 0; i < nSHit; i++)
        {
            StackHit *h = &sHit[i];
            Put(i ? ", " : " ");
            Put("thread ");
            PutU(h->tid);
            if (h->reg) Put(" register");
            else
            {
                Put(" stack ");
                PutX(h->depth);
                Put(" below its base (");
                PutX(h->fromTop);
                Put(" above its top)");
            }
            Put(" -> ");
            PutKlass(h->tk);
            Put(" L");
            PutU((uint64_t)h->lvl);
            if (!h->exact) Put(" inside");
        }
        Put(")");
    }
    Put(" || module data: ");
    PutU((uint64_t)mHits);
    Put(" words");
    if (mHits)
    {
        Put(" (");
        int shown = 0;
        for (int i = 0; i < nMod && shown < 8; i++)
        {
            if (!modHits[i]) continue;
            if (shown++) Put(", ");
            const unsigned short *w = modName[i];
            while (*w) PutC((char)(*w < 128 ? *w : '?')), w++;
            PutC(' ');
            PutU((uint64_t)modHits[i]);
        }
        Put("; e.g.");
        for (int i = 0; i < nMHit; i++)
        {
            ModHit *h = &mHit[i];
            Put(i ? ", " : " ");
            const unsigned short *w = modName[h->mi];
            while (*w) PutC((char)(*w < 128 ? *w : '?')), w++;
            Put("+");
            PutX(h->off);
            Put(" -> ");
            PutKlass(h->tk);
            Put(" L");
            PutU((uint64_t)h->lvl);
            if (!h->exact) Put(" inside");
        }
        Put(")");
    }
    ScrRelease();
    iv = NULL;
    dObj = NULL;
    p_gc_on();
    return p_string_new(p_domain_get(), rep);
}

// for the managed side, after a scan: the weak tables found, by address, to be named from the static fields
static int32_t IcTableCount(void) { return nEph; }
static int64_t IcTableAt(int32_t i) { return i >= 0 && i < nEph ? (int64_t)eph[i].owner : 0; }
static int64_t IcAddrOf(void *o) { return (int64_t)(uintptr_t)o; }

__declspec(dllexport) int PFP_Init(void)
{
    HMODULE m = GetModuleHandleA("mono-2.0-bdwgc.dll");
    if (!m) return -1;
    p_alloc = (allocate_struct_t)GetProcAddress(m, "mono_unity_liveness_allocate_struct");
    p_root = (calc_root_t)GetProcAddress(m, "mono_unity_liveness_calculation_from_root");
    p_statics = (state_t)GetProcAddress(m, "mono_unity_liveness_calculation_from_statics");
    p_finalize = (state_t)GetProcAddress(m, "mono_unity_liveness_finalize");
    p_free = (state_t)GetProcAddress(m, "mono_unity_liveness_free_struct");
    p_handles = (foreach_t)GetProcAddress(m, "mono_unity_gc_handles_foreach_get_target");
    p_class_from_type = (ptr_ptr_t)GetProcAddress(m, "mono_class_from_mono_type");
    p_refl_type_get_type = (ptr_ptr_t)GetProcAddress(m, "mono_reflection_type_get_type");
    p_icall = (add_icall_t)GetProcAddress(m, "mono_add_internal_call");
    p_gc_off = (void_t)GetProcAddress(m, "mono_unity_gc_disable");
    p_gc_on = (void_t)GetProcAddress(m, "mono_unity_gc_enable");
    if (!p_alloc || !p_root || !p_statics || !p_finalize || !p_free || !p_handles || !p_class_from_type || !p_refl_type_get_type
        || !p_icall || !p_gc_off || !p_gc_on) return -2;
    p_icall("PerfFixesNativeProbe::Reset", (const void *)IcReset);
    p_icall("PerfFixesNativeProbe::SetFilter", (const void *)IcSetFilter);
    p_icall("PerfFixesNativeProbe::AddRoot", (const void *)IcAddRoot);
    p_icall("PerfFixesNativeProbe::AddTarget", (const void *)IcAddTarget);
    p_icall("PerfFixesNativeProbe::Block", (const void *)IcBlock);
    p_icall("PerfFixesNativeProbe::Run", (const void *)IcRun);
    p_icall("PerfFixesNativeProbe::TargetRoot", (const void *)IcTargetRoot);
    p_icall("PerfFixesNativeProbe::GivenCount", (const void *)IcGivenCount);
    p_icall("PerfFixesNativeProbe::RootCount", (const void *)IcRootCount);
    p_icall("PerfFixesNativeProbe::RootAt", (const void *)IcRootAt);
    p_icall("PerfFixesNativeProbe::Reported", (const void *)IcReported);
    p_icall("PerfFixesNativeProbe::Finish", (const void *)IcFinish);
    // the scan (optional: without these it says so)
    p_heap_foreach = (heap_foreach_t)GetProcAddress(m, "mono_unity_gc_heap_foreach");
    p_get_size = (get_size_t)GetProcAddress(m, "mono_object_get_size");
    p_class_name = (class_name_t)GetProcAddress(m, "mono_class_get_name");
    p_class_ns = (class_name_t)GetProcAddress(m, "mono_class_get_namespace");
    p_domain_get = (domain_get_t)GetProcAddress(m, "mono_domain_get");
    p_string_new = (string_new_t)GetProcAddress(m, "mono_string_new");
    p_pending_fin = (int_t)GetProcAddress(m, "mono_gc_pending_finalizers");
    p_class_get_type = (ptr_ptr_t)GetProcAddress(m, "mono_class_get_type");
    p_type_get_name = (type_name_t)GetProcAddress(m, "mono_type_get_name");
    p_mono_free = (free_t)GetProcAddress(m, "mono_free");
    p_icall("PerfFixesNativeProbe::TableCount", (const void *)IcTableCount);
    p_icall("PerfFixesNativeProbe::TableAt", (const void *)IcTableAt);
    p_icall("PerfFixesNativeProbe::AddrOf", (const void *)IcAddrOf);
    HMODULE nt = GetModuleHandleA("ntdll.dll");
    p_ntqit = nt ? (ntqit_t)GetProcAddress(nt, "NtQueryInformationThread") : NULL;
    p_icall("PerfFixesNativeProbe::Scan", (const void *)IcScan);
    return 0;
}
