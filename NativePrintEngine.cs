using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace NewPrintAssistant
{
    internal sealed class NativePrintEngine : IDisposable
    {
        private readonly IntPtr _module;
        private readonly PrintInvokeDelegate _printInvoke;
        private readonly GetStyleNamesDelegate _getStyleNames;

        public NativePrintEngine(string runtimeDirectory)
        {
            string dllPath = Path.Combine(runtimeDirectory, "CPrint.dll");
            if (!File.Exists(dllPath))
                throw new FileNotFoundException("找不到 CPrint.dll。", dllPath);

            Environment.CurrentDirectory = runtimeDirectory;
            _module = LoadLibrary(dllPath);
            if (_module == IntPtr.Zero)
                throw new Win32Exception(Marshal.GetLastWin32Error(), "加载 CPrint.dll 失败。");

            try
            {
                _printInvoke = GetExport<PrintInvokeDelegate>("PrintInvoke");
                _getStyleNames = GetExport<GetStyleNamesDelegate>("GetStyleNames");
            }
            catch
            {
                FreeLibrary(_module);
                throw;
            }
        }

        public void Invoke(string methodName, string parameter)
        {
            _printInvoke(methodName ?? string.Empty, parameter ?? string.Empty);
        }

        public string GetStyleNames(string reportName)
        {
            var buffer = new StringBuilder(4096);
            _getStyleNames(reportName ?? string.Empty, buffer);
            return buffer.ToString();
        }

        public void Dispose()
        {
            if (_module != IntPtr.Zero)
                FreeLibrary(_module);
        }

        private T GetExport<T>(string name) where T : class
        {
            IntPtr address = GetProcAddress(_module, name);
            if (address == IntPtr.Zero)
                throw new Win32Exception(Marshal.GetLastWin32Error(), "找不到 CPrint.dll 导出函数：" + name);
            return Marshal.GetDelegateForFunctionPointer(address, typeof(T)) as T;
        }

        [UnmanagedFunctionPointer(CallingConvention.StdCall, CharSet = CharSet.Ansi)]
        private delegate void PrintInvokeDelegate(
            [MarshalAs(UnmanagedType.LPStr)] string methodName,
            [MarshalAs(UnmanagedType.LPStr)] string parameter);

        [UnmanagedFunctionPointer(CallingConvention.StdCall, CharSet = CharSet.Ansi)]
        private delegate int GetStyleNamesDelegate(
            [MarshalAs(UnmanagedType.LPStr)] string reportName,
            StringBuilder styleNames);

        [DllImport("kernel32.dll", CharSet = CharSet.Ansi, SetLastError = true)]
        private static extern IntPtr LoadLibrary(string fileName);

        [DllImport("kernel32.dll", CharSet = CharSet.Ansi, SetLastError = true)]
        private static extern IntPtr GetProcAddress(IntPtr module, string methodName);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool FreeLibrary(IntPtr module);
    }
}
