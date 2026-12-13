using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

// Native P/Invoke wrapper for ONNX Runtime C API (onnxruntime.dll v1.14+ / v1.24.x).
// Keeps OrtEnv and OrtSession instances resident in memory for zero-Python,
// low-latency, leak-free inference on .NET Framework 4.8 (x64).
sealed class OnnxSession : IDisposable {
    const uint ORT_API_VERSION = 20;
    const int ORT_LOGGING_LEVEL_WARNING = 2;
    const int ORT_ENABLE_ALL = 99;
    const int ONNX_TENSOR_ELEMENT_DATA_TYPE_FLOAT = 1;
    const int ORT_ARENA_ALLOCATOR = 1;
    const int ORT_MEM_TYPE_DEFAULT = 0;

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern IntPtr LoadLibrary(string lpFileName);

    [DllImport("kernel32.dll", CharSet = CharSet.Ansi, SetLastError = true)]
    static extern IntPtr GetProcAddress(IntPtr hModule, string procName);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    delegate IntPtr GetApiBaseDelegate();

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    delegate IntPtr GetApiDelegate(uint version);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    delegate IntPtr GetErrorMessageDelegate(IntPtr status);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    delegate IntPtr CreateEnvDelegate(int logLevel, [MarshalAs(UnmanagedType.LPStr)] string logId, out IntPtr env);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    delegate IntPtr CreateSessionDelegate(IntPtr env, [MarshalAs(UnmanagedType.LPWStr)] string modelPath, IntPtr options, out IntPtr session);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    delegate IntPtr RunDelegate(IntPtr session, IntPtr runOptions, IntPtr[] inputNames, IntPtr[] inputs, UIntPtr inputLen, IntPtr[] outputNames, UIntPtr outputLen, IntPtr[] outputs);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    delegate IntPtr CreateSessionOptionsDelegate(out IntPtr options);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    delegate IntPtr SetSessionGraphOptimizationLevelDelegate(IntPtr options, int level);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    delegate IntPtr SetIntraOpNumThreadsDelegate(IntPtr options, int numThreads);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    delegate IntPtr SessionGetInputCountDelegate(IntPtr session, out UIntPtr count);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    delegate IntPtr SessionGetOutputCountDelegate(IntPtr session, out UIntPtr count);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    delegate IntPtr SessionGetNameDelegate(IntPtr session, UIntPtr index, IntPtr allocator, out IntPtr name);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    delegate IntPtr CreateTensorWithDataAsOrtValueDelegate(IntPtr memInfo, IntPtr data, UIntPtr dataByteLen, long[] shape, UIntPtr shapeLen, int elemType, out IntPtr value);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    delegate IntPtr GetTensorMutableDataDelegate(IntPtr value, out IntPtr data);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    delegate IntPtr GetDimensionsCountDelegate(IntPtr info, out UIntPtr count);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    delegate IntPtr GetDimensionsDelegate(IntPtr info, long[] dims, UIntPtr count);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    delegate IntPtr GetTensorShapeElementCountDelegate(IntPtr info, out UIntPtr count);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    delegate IntPtr GetTensorTypeAndShapeDelegate(IntPtr value, out IntPtr info);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    delegate IntPtr CreateCpuMemoryInfoDelegate(int allocType, int memType, out IntPtr memInfo);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    delegate IntPtr AllocatorFreeDelegate(IntPtr allocator, IntPtr ptr);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    delegate IntPtr GetAllocatorWithDefaultOptionsDelegate(out IntPtr allocator);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    delegate void ReleaseHandleDelegate(IntPtr handle);

    sealed class OrtApiTable {
        public readonly GetErrorMessageDelegate GetErrorMessage;
        public readonly CreateEnvDelegate CreateEnv;
        public readonly CreateSessionDelegate CreateSession;
        public readonly RunDelegate Run;
        public readonly CreateSessionOptionsDelegate CreateSessionOptions;
        public readonly SetSessionGraphOptimizationLevelDelegate SetOptLevel;
        public readonly SetIntraOpNumThreadsDelegate SetIntraOpThreads;
        public readonly SessionGetInputCountDelegate GetInputCount;
        public readonly SessionGetOutputCountDelegate GetOutputCount;
        public readonly SessionGetNameDelegate GetInputName;
        public readonly SessionGetNameDelegate GetOutputName;
        public readonly CreateTensorWithDataAsOrtValueDelegate CreateTensorWithData;
        public readonly GetTensorMutableDataDelegate GetTensorMutableData;
        public readonly GetDimensionsCountDelegate GetDimensionsCount;
        public readonly GetDimensionsDelegate GetDimensions;
        public readonly GetTensorShapeElementCountDelegate GetTensorShapeElementCount;
        public readonly GetTensorTypeAndShapeDelegate GetTensorTypeAndShape;
        public readonly CreateCpuMemoryInfoDelegate CreateCpuMemoryInfo;
        public readonly AllocatorFreeDelegate AllocatorFree;
        public readonly GetAllocatorWithDefaultOptionsDelegate GetDefaultAllocator;
        public readonly ReleaseHandleDelegate ReleaseEnv;
        public readonly ReleaseHandleDelegate ReleaseStatus;
        public readonly ReleaseHandleDelegate ReleaseMemoryInfo;
        public readonly ReleaseHandleDelegate ReleaseSession;
        public readonly ReleaseHandleDelegate ReleaseValue;
        public readonly ReleaseHandleDelegate ReleaseTensorTypeAndShapeInfo;
        public readonly ReleaseHandleDelegate ReleaseSessionOptions;

        readonly IntPtr apiPtr;

        T Slot<T>(int index) where T : class {
            IntPtr fn = Marshal.ReadIntPtr(apiPtr, index * IntPtr.Size);
            return Marshal.GetDelegateForFunctionPointer(fn, typeof(T)) as T;
        }

        public OrtApiTable(IntPtr apiPtr) {
            this.apiPtr = apiPtr;
            GetErrorMessage = Slot<GetErrorMessageDelegate>(2);
            CreateEnv = Slot<CreateEnvDelegate>(3);
            CreateSession = Slot<CreateSessionDelegate>(7);
            Run = Slot<RunDelegate>(9);
            CreateSessionOptions = Slot<CreateSessionOptionsDelegate>(10);
            SetOptLevel = Slot<SetSessionGraphOptimizationLevelDelegate>(23);
            SetIntraOpThreads = Slot<SetIntraOpNumThreadsDelegate>(24);
            GetInputCount = Slot<SessionGetInputCountDelegate>(30);
            GetOutputCount = Slot<SessionGetOutputCountDelegate>(31);
            GetInputName = Slot<SessionGetNameDelegate>(36);
            GetOutputName = Slot<SessionGetNameDelegate>(37);
            CreateTensorWithData = Slot<CreateTensorWithDataAsOrtValueDelegate>(49);
            GetTensorMutableData = Slot<GetTensorMutableDataDelegate>(51);
            GetDimensionsCount = Slot<GetDimensionsCountDelegate>(61);
            GetDimensions = Slot<GetDimensionsDelegate>(62);
            GetTensorShapeElementCount = Slot<GetTensorShapeElementCountDelegate>(64);
            GetTensorTypeAndShape = Slot<GetTensorTypeAndShapeDelegate>(65);
            CreateCpuMemoryInfo = Slot<CreateCpuMemoryInfoDelegate>(69);
            AllocatorFree = Slot<AllocatorFreeDelegate>(76);
            GetDefaultAllocator = Slot<GetAllocatorWithDefaultOptionsDelegate>(78);
            ReleaseEnv = Slot<ReleaseHandleDelegate>(92);
            ReleaseStatus = Slot<ReleaseHandleDelegate>(93);
            ReleaseMemoryInfo = Slot<ReleaseHandleDelegate>(94);
            ReleaseSession = Slot<ReleaseHandleDelegate>(95);
            ReleaseValue = Slot<ReleaseHandleDelegate>(96);
            ReleaseTensorTypeAndShapeInfo = Slot<ReleaseHandleDelegate>(99);
            ReleaseSessionOptions = Slot<ReleaseHandleDelegate>(100);
        }
    }

    static readonly object initLock = new object();
    static OrtApiTable api;
    static IntPtr sharedEnv;
    static IntPtr sharedMemInfo;
    static IntPtr sharedAllocator;
    static string loadedDllPath = "";

    public static string LoadedDllPath { get { return loadedDllPath; } }

    public static string FindBundledFile(params string[] relativeCandidates) {
        string baseDir = AppDomain.CurrentDomain.BaseDirectory;
        string[] roots = {
            baseDir,
            Path.GetFullPath(Path.Combine(baseDir, "..")),
            Path.GetFullPath(Path.Combine(baseDir, "..", ".."))
        };
        foreach (string root in roots) {
            foreach (string rel in relativeCandidates) {
                string p = Path.Combine(root, rel);
                if (File.Exists(p)) return p;
            }
        }
        return null;
    }

    static void EnsureRuntime() {
        if (api != null) return;
        lock (initLock) {
            if (api != null) return;
            if (IntPtr.Size != 8) {
                throw new PlatformNotSupportedException("ONNX Runtime 推理需要 64 位进程（x64）。");
            }
            string sharedDll = FindBundledFile("onnxruntime_providers_shared.dll", Path.Combine("models", "onnxruntime_providers_shared.dll"), Path.Combine("engine", "onnxruntime", "onnxruntime_providers_shared.dll"));
            if (sharedDll != null) LoadLibrary(sharedDll);

            string dll = FindBundledFile(
                "onnxruntime.dll",
                Path.Combine("models", "onnxruntime.dll"),
                Path.Combine("engine", "onnxruntime", "onnxruntime.dll"),
                Path.Combine("engine", "px0", "onnxruntime.dll"),
                Path.Combine("engine", "onnxruntime", "extracted", "runtimes", "win-x64", "native", "onnxruntime.dll")
            );
            if (dll == null) {
                throw new FileNotFoundException("未找到 onnxruntime.dll，请确认模型与运行时已随包分发。");
            }
            IntPtr mod = LoadLibrary(dll);
            if (mod == IntPtr.Zero) {
                int err = Marshal.GetLastWin32Error();
                throw new DllNotFoundException("无法加载 onnxruntime.dll (" + dll + "), Win32=" + err);
            }
            loadedDllPath = dll;
            IntPtr getBasePtr = GetProcAddress(mod, "OrtGetApiBase");
            if (getBasePtr == IntPtr.Zero) throw new EntryPointNotFoundException("OrtGetApiBase");
            var getBase = (GetApiBaseDelegate)Marshal.GetDelegateForFunctionPointer(getBasePtr, typeof(GetApiBaseDelegate));
            IntPtr apiBase = getBase();
            IntPtr getApiPtr = Marshal.ReadIntPtr(apiBase, 0);
            var getApi = (GetApiDelegate)Marshal.GetDelegateForFunctionPointer(getApiPtr, typeof(GetApiDelegate));
            IntPtr rawApi = getApi(ORT_API_VERSION);
            if (rawApi == IntPtr.Zero) {
                rawApi = getApi(14);
            }
            if (rawApi == IntPtr.Zero) throw new InvalidOperationException("无法获取 OrtApi 接口表。");
            var table = new OrtApiTable(rawApi);

            IntPtr env;
            Check(table, table.CreateEnv(ORT_LOGGING_LEVEL_WARNING, "BoardHint", out env));
            IntPtr memInfo;
            Check(table, table.CreateCpuMemoryInfo(ORT_ARENA_ALLOCATOR, ORT_MEM_TYPE_DEFAULT, out memInfo));
            IntPtr alloc;
            Check(table, table.GetDefaultAllocator(out alloc));

            sharedEnv = env;
            sharedMemInfo = memInfo;
            sharedAllocator = alloc;
            api = table;
        }
    }

    static void Check(OrtApiTable table, IntPtr status) {
        if (status == IntPtr.Zero) return;
        string msg = "ONNX Runtime error";
        try {
            IntPtr ptr = table.GetErrorMessage(status);
            if (ptr != IntPtr.Zero) msg = Marshal.PtrToStringAnsi(ptr) ?? msg;
        } finally {
            table.ReleaseStatus(status);
        }
        throw new InvalidOperationException(msg);
    }

    readonly object runLock = new object();
    IntPtr session;
    string[] inputNames;
    string[] outputNames;
    IntPtr[] inputNamePtrs;
    IntPtr[] outputNamePtrs;
    bool disposed;

    public string[] InputNames { get { return inputNames; } }
    public string[] OutputNames { get { return outputNames; } }

    public OnnxSession(string modelPath, int intraOpThreads = 4) {
        if (string.IsNullOrEmpty(modelPath) || !File.Exists(modelPath)) {
            throw new FileNotFoundException("未找到 ONNX 模型文件: " + modelPath);
        }
        EnsureRuntime();

        IntPtr opts = IntPtr.Zero;
        try {
            Check(api, api.CreateSessionOptions(out opts));
            Check(api, api.SetOptLevel(opts, ORT_ENABLE_ALL));
            Check(api, api.SetIntraOpThreads(opts, Math.Max(1, intraOpThreads)));
            Check(api, api.CreateSession(sharedEnv, modelPath, opts, out session));
        } finally {
            if (opts != IntPtr.Zero) api.ReleaseSessionOptions(opts);
        }

        UIntPtr inCount, outCount;
        Check(api, api.GetInputCount(session, out inCount));
        Check(api, api.GetOutputCount(session, out outCount));

        inputNames = new string[(int)inCount];
        inputNamePtrs = new IntPtr[(int)inCount];
        for (int i = 0; i < inputNames.Length; i++) {
            IntPtr namePtr;
            Check(api, api.GetInputName(session, (UIntPtr)i, sharedAllocator, out namePtr));
            try {
                inputNames[i] = Marshal.PtrToStringAnsi(namePtr);
                inputNamePtrs[i] = Marshal.StringToHGlobalAnsi(inputNames[i]);
            } finally {
                api.AllocatorFree(sharedAllocator, namePtr);
            }
        }

        outputNames = new string[(int)outCount];
        outputNamePtrs = new IntPtr[(int)outCount];
        for (int i = 0; i < outputNames.Length; i++) {
            IntPtr namePtr;
            Check(api, api.GetOutputName(session, (UIntPtr)i, sharedAllocator, out namePtr));
            try {
                outputNames[i] = Marshal.PtrToStringAnsi(namePtr);
                outputNamePtrs[i] = Marshal.StringToHGlobalAnsi(outputNames[i]);
            } finally {
                api.AllocatorFree(sharedAllocator, namePtr);
            }
        }
    }

    public sealed class TensorOutput {
        public float[] Data;
        public long[] Shape;
    }

    public TensorOutput[] RunFloat(float[] inputData, long[] inputShape) {
        if (disposed) throw new ObjectDisposedException("OnnxSession");
        if (inputData == null) throw new ArgumentNullException("inputData");
        if (inputShape == null) throw new ArgumentNullException("inputShape");

        lock (runLock) {
            if (disposed) throw new ObjectDisposedException("OnnxSession");
            var pin = GCHandle.Alloc(inputData, GCHandleType.Pinned);
            IntPtr inputVal = IntPtr.Zero;
            var outputVals = new IntPtr[outputNamePtrs.Length];
            try {
                UIntPtr byteLen = (UIntPtr)(inputData.Length * sizeof(float));
                Check(api, api.CreateTensorWithData(
                    sharedMemInfo,
                    pin.AddrOfPinnedObject(),
                    byteLen,
                    inputShape,
                    (UIntPtr)inputShape.Length,
                    ONNX_TENSOR_ELEMENT_DATA_TYPE_FLOAT,
                    out inputVal));

                IntPtr[] inVals = { inputVal };
                Check(api, api.Run(
                    session,
                    IntPtr.Zero,
                    inputNamePtrs,
                    inVals,
                    (UIntPtr)1,
                    outputNamePtrs,
                    (UIntPtr)outputNamePtrs.Length,
                    outputVals));

                var results = new TensorOutput[outputVals.Length];
                for (int i = 0; i < outputVals.Length; i++) {
                    IntPtr ov = outputVals[i];
                    IntPtr info = IntPtr.Zero;
                    try {
                        Check(api, api.GetTensorTypeAndShape(ov, out info));
                        UIntPtr dimCount, elemCount;
                        Check(api, api.GetDimensionsCount(info, out dimCount));
                        var dims = new long[(int)dimCount];
                        if (dims.Length > 0) Check(api, api.GetDimensions(info, dims, dimCount));
                        Check(api, api.GetTensorShapeElementCount(info, out elemCount));
                        IntPtr dataPtr;
                        Check(api, api.GetTensorMutableData(ov, out dataPtr));
                        var buf = new float[(int)elemCount];
                        if (buf.Length > 0) Marshal.Copy(dataPtr, buf, 0, buf.Length);
                        results[i] = new TensorOutput { Data = buf, Shape = dims };
                    } finally {
                        if (info != IntPtr.Zero) api.ReleaseTensorTypeAndShapeInfo(info);
                    }
                }
                return results;
            } finally {
                for (int i = 0; i < outputVals.Length; i++) {
                    if (outputVals[i] != IntPtr.Zero) api.ReleaseValue(outputVals[i]);
                }
                if (inputVal != IntPtr.Zero) api.ReleaseValue(inputVal);
                if (pin.IsAllocated) pin.Free();
            }
        }
    }

    public void Dispose() {
        lock (runLock) {
            if (disposed) return;
            disposed = true;
            if (session != IntPtr.Zero) { api.ReleaseSession(session); session = IntPtr.Zero; }
            if (inputNamePtrs != null) {
                for (int i = 0; i < inputNamePtrs.Length; i++) {
                    if (inputNamePtrs[i] != IntPtr.Zero) { Marshal.FreeHGlobal(inputNamePtrs[i]); inputNamePtrs[i] = IntPtr.Zero; }
                }
            }
            if (outputNamePtrs != null) {
                for (int i = 0; i < outputNamePtrs.Length; i++) {
                    if (outputNamePtrs[i] != IntPtr.Zero) { Marshal.FreeHGlobal(outputNamePtrs[i]); outputNamePtrs[i] = IntPtr.Zero; }
                }
            }
        }
    }
}
